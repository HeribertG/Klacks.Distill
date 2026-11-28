// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// "Mark all shown done": 200 with the number when the count of the notes created up to the list time still matches, 409 when it does
/// not, 400 for every malformed body, another tab or a missing or invalid list time, 401 without a session, 403 without the request
/// header, and nothing marked in every refused case. The list time comes from <c>GET /api/notes/counts</c> on a test clock that stands
/// a fraction of a millisecond after a whole second, so the cut to whole milliseconds shows.
/// </summary>
[TestFixture]
public class NoteBulkDoneApiTests
{
    private const string BulkPath = "/api/notes/done";
    private const string CountsPath = "/api/notes/counts";
    private const string JsonMediaType = "application/json";
    private const string ListedAtProperty = "listedAtUtc";
    private const string ListedAtKey = "ListedAtUtc";
    private const string WholeSecondUtcFormat = "yyyy-MM-dd'T'HH:mm:ss'Z'";
    private const string PlusOneHourFormat = "yyyy-MM-dd'T'HH:mm:ss.fff'+01:00'";
    private const string RoundTripFormat = "O";
    private const int Notes = 3;
    private const int Backlog = 20;
    private const long SubMillisecondTicks = 4_567;

    private static readonly DateTimeOffset Start = new DateTimeOffset(2026, 11, 28, 9, 0, 0, TimeSpan.Zero).AddTicks(SubMillisecondTicks);

    private AdjustableTimeProvider _clock = null!;
    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _clock = new AdjustableTimeProvider(Start);
        _factory = new DistillApiFactory(services => services.AddSingleton<TimeProvider>(_clock));
        _client = await _factory.CreateSignedInClientAsync();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [Test]
    public async Task Marking_all_shown_answers_200_with_the_number_and_empties_the_open_tab()
    {
        await SeedAsync(await NoteStateSeed.AccountAsync());

        var response = await PostAsync(_client, Body("Open", Notes, await ListedAtAsync()));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("marked").GetInt32().ShouldBe(Notes);
        (await DoneAsync()).ShouldBe(Notes);
    }

    [Test]
    public async Task A_count_that_differs_from_the_tab_is_409_without_detail_and_marks_nothing()
    {
        await SeedAsync(await NoteStateSeed.AccountAsync());

        var response = await PostAsync(_client, Body("Open", Notes - 1, await ListedAtAsync()));

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var root = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        root.GetProperty("status").GetInt32().ShouldBe((int)HttpStatusCode.Conflict);
        root.TryGetProperty("detail", out _).ShouldBeFalse();
        (await DoneAsync()).ShouldBe(0);
    }

    [Test]
    public async Task The_filters_of_the_body_narrow_what_is_marked()
    {
        var shown = await NoteStateSeed.AccountAsync();
        await SeedAsync(shown);
        await SeedAsync(await NoteStateSeed.AccountAsync());

        var response = await PostAsync(
            _client, $"{{\"filter\":{{\"state\":\"Open\",\"accountId\":\"{shown}\"}},\"count\":{Notes},\"listedAtUtc\":\"{await ListedAtAsync()}\"}}");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await DoneAsync()).ShouldBe(Notes);
    }

    [Test]
    public async Task The_largest_allowed_count_is_a_number_the_route_accepts()
    {
        await SeedAsync(await NoteStateSeed.AccountAsync());

        var response = await PostAsync(_client, Body("Open", NoteStateLimits.MaxBulkDoneCount, await ListedAtAsync()));

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task The_counts_answer_their_list_time_cut_down_to_whole_milliseconds()
    {
        var now = _clock.GetUtcNow().UtcDateTime;

        var listedAt = await ListedAtAsync();

        listedAt.ShouldBe(now.AddTicks(-SubMillisecondTicks).ToString(WholeSecondUtcFormat));
    }

    [Test]
    public async Task A_note_left_and_another_arrived_after_the_counts_is_409_and_fresh_counts_mark_exactly_the_notes_listed()
    {
        var accountId = await NoteStateSeed.AccountAsync();
        var backlog = await NoteStateSeed.NotesAsync(accountId, Enumerable.Range(0, Backlog)
            .Select(index => ($"Backlog {index}", NoteStateSeed.Received, (Action<MessageNote>?)null))
            .ToList());
        var (firstOpen, firstListedAt) = await CountsAsync();
        firstOpen.ShouldBe(Backlog);
        (await _client.PutAsync($"/api/notes/{backlog[0]}/done", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        _clock.Advance(TimeSpan.FromMinutes(1));
        var arrived = await NewNoteAsync(accountId, "Arrived after the first counts");

        var stale = await PostAsync(_client, Body("Open", Backlog, firstListedAt));

        stale.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await DoneUtcAsync(arrived)).ShouldBeNull();
        (await DoneAsync()).ShouldBe(1);

        _clock.Advance(TimeSpan.FromMinutes(1));
        var (freshOpen, freshListedAt) = await CountsAsync();
        freshOpen.ShouldBe(Backlog);
        _clock.Advance(TimeSpan.FromMinutes(1));
        var newest = await NewNoteAsync(accountId, "Arrived after the fresh counts");

        var fresh = await PostAsync(_client, Body("Open", Backlog, freshListedAt));

        fresh.StatusCode.ShouldBe(HttpStatusCode.OK);
        JsonDocument.Parse(await fresh.Content.ReadAsStringAsync()).RootElement.GetProperty("marked").GetInt32().ShouldBe(Backlog);
        (await DoneUtcAsync(arrived)).ShouldNotBeNull();
        (await DoneUtcAsync(newest)).ShouldBeNull();
        foreach (var id in backlog)
        {
            (await DoneUtcAsync(id)).ShouldNotBeNull();
        }

        (await DoneAsync()).ShouldBe(Backlog + 1);
    }

    [Test]
    public async Task A_note_created_in_the_millisecond_of_the_counts_but_after_the_list_time_is_neither_counted_nor_marked()
    {
        var accountId = await NoteStateSeed.AccountAsync();
        var listedAt = _clock.GetUtcNow().UtcDateTime.AddTicks(-SubMillisecondTicks);
        var before = await NoteStateSeed.NoteAsync(accountId, "Before", facts: note => note.CreatedUtc = listedAt.AddTicks(-TimeSpan.TicksPerMicrosecond));
        var at = await NoteStateSeed.NoteAsync(accountId, "At", facts: note => note.CreatedUtc = listedAt);
        var after = await NoteStateSeed.NoteAsync(accountId, "After", facts: note => note.CreatedUtc = listedAt.AddTicks(TimeSpan.TicksPerMicrosecond));

        var (open, answeredListedAt) = await CountsAsync();
        var response = await PostAsync(_client, Body("Open", open, answeredListedAt));

        open.ShouldBe(2);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await DoneUtcAsync(before)).ShouldNotBeNull();
        (await DoneUtcAsync(at)).ShouldNotBeNull();
        (await DoneUtcAsync(after)).ShouldBeNull();
    }

    [Test]
    public async Task A_list_time_with_an_offset_is_the_same_instant()
    {
        await SeedAsync(await NoteStateSeed.AccountAsync());
        var listedAt = _clock.GetUtcNow().UtcDateTime.AddTicks(-SubMillisecondTicks).AddHours(1);

        var response = await PostAsync(_client, Body("Open", Notes, listedAt.ToString(PlusOneHourFormat)));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await DoneAsync()).ShouldBe(Notes);
    }

    [Test]
    public async Task A_list_time_up_to_the_tolerance_after_the_server_time_is_accepted()
    {
        await SeedAsync(await NoteStateSeed.AccountAsync());
        var aheadUtc = _clock.GetUtcNow().UtcDateTime.AddSeconds(NoteStateLimits.MaxListedAtAheadSeconds);

        var response = await PostAsync(_client, Body("Open", Notes, aheadUtc.ToString(RoundTripFormat)));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task A_list_time_beyond_the_tolerance_after_the_server_time_is_400_and_marks_nothing()
    {
        await SeedAsync(await NoteStateSeed.AccountAsync());
        var aheadUtc = _clock.GetUtcNow().UtcDateTime.AddSeconds(NoteStateLimits.MaxListedAtAheadSeconds).AddTicks(TimeSpan.TicksPerMillisecond);

        var response = await PostAsync(_client, Body("Open", Notes, aheadUtc.ToString(RoundTripFormat)));

        await ShouldBeBadRequestWithKeyAsync(response, ListedAtKey);
        (await DoneAsync()).ShouldBe(0);
    }

    [TestCase("{\"filter\":{\"state\":\"Open\"},\"count\":3}", ListedAtKey)]
    [TestCase("{\"filter\":{\"state\":\"Open\"},\"count\":3,\"listedAtUtc\":null}", ListedAtKey)]
    [TestCase("{\"filter\":{\"state\":\"Open\"},\"count\":3,\"listedAtUtc\":\"\"}", ListedAtKey)]
    [TestCase("{\"filter\":{\"state\":\"Open\"},\"count\":3,\"listedAtUtc\":\"2026-11-28T09:00:00\"}", ListedAtKey)]
    [TestCase("{\"filter\":{\"state\":\"Open\"},\"count\":3,\"listedAtUtc\":\"2026-11-28\"}", ListedAtKey)]
    [TestCase("{\"filter\":{\"state\":\"Open\"},\"count\":3,\"listedAtUtc\":\"28.11.2026 09:00:00 +00:00\"}", ListedAtKey)]
    [TestCase("{\"filter\":{\"state\":\"Open\"},\"count\":3,\"listedAtUtc\":\"yesterday\"}", ListedAtKey)]
    [TestCase("{\"filter\":{\"state\":\"Open\"},\"count\":3,\"listedAtUtc\":1764320400}", "$.listedAtUtc")]
    public async Task A_missing_or_invalid_list_time_is_400_and_marks_nothing(string body, string key)
    {
        await SeedAsync(await NoteStateSeed.AccountAsync());

        var response = await PostAsync(_client, body);

        await ShouldBeBadRequestWithKeyAsync(response, key);
        (await DoneAsync()).ShouldBe(0);
    }

    [TestCase("{\"filter\":{\"state\":\"Done\"},\"count\":1}", "Filter.State")]
    [TestCase("{\"filter\":{\"state\":\"All\"},\"count\":1}", "Filter.State")]
    [TestCase("{\"filter\":{\"state\":7},\"count\":1}", "Filter.State")]
    [TestCase("{\"filter\":{},\"count\":1}", "Filter.State")]
    [TestCase("{\"filter\":{\"state\":\"Open\"}}", "Count")]
    [TestCase("{\"filter\":{\"state\":\"Open\"},\"count\":0}", "Count")]
    [TestCase("{\"filter\":{\"state\":\"Open\"},\"count\":100001}", "Count")]
    [TestCase("{\"count\":1}", "Filter")]
    [TestCase("{\"filter\":{\"state\":\"Open\",\"minImportance\":9},\"count\":1}", "Filter.MinImportance")]
    [TestCase("{\"filter\":{\"state\":\"Open\",\"search\":\"a b c d e f\"},\"count\":1}", "Filter.Search")]
    public async Task A_malformed_body_or_another_tab_is_400_and_marks_nothing(string body, string key)
    {
        await SeedAsync(await NoteStateSeed.AccountAsync());
        var withListedAt = JsonNode.Parse(body)!.AsObject();
        withListedAt[ListedAtProperty] = await ListedAtAsync();

        var response = await PostAsync(_client, withListedAt.ToJsonString());

        await ShouldBeBadRequestWithKeyAsync(response, key);
        (await DoneAsync()).ShouldBe(0);
    }

    [Test]
    public async Task Without_a_session_401_without_the_header_403_and_nothing_marked()
    {
        await SeedAsync(await NoteStateSeed.AccountAsync());
        using var anonymous = _factory.CreateGuardedClient();
        using var unguarded = await _factory.CreateSignedInClientAsync(guarded: false);
        var body = Body("Open", Notes, await ListedAtAsync());

        (await PostAsync(anonymous, body)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await PostAsync(unguarded, body)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await DoneAsync()).ShouldBe(0);
    }

    private static string Body(string state, int count, string listedAtUtc) =>
        $"{{\"filter\":{{\"state\":\"{state}\"}},\"count\":{count},\"listedAtUtc\":\"{listedAtUtc}\"}}";

    private static async Task ShouldBeBadRequestWithKeyAsync(HttpResponseMessage response, string key)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("errors")
            .EnumerateObject().Select(property => property.Name).ShouldContain(key);
    }

    private async Task<string> ListedAtAsync() => (await CountsAsync()).ListedAtUtc;

    private async Task<(int Open, string ListedAtUtc)> CountsAsync()
    {
        var root = JsonDocument.Parse(await _client.GetStringAsync(CountsPath)).RootElement;
        return (root.GetProperty("open").GetInt32(), root.GetProperty(ListedAtProperty).GetString()!);
    }

    private async Task<Guid> NewNoteAsync(Guid accountId, string subject)
    {
        var createdUtc = _clock.GetUtcNow().UtcDateTime;
        return await NoteStateSeed.NoteAsync(accountId, subject, NoteStateSeed.Received, note => note.CreatedUtc = createdUtc);
    }

    private static async Task SeedAsync(Guid accountId)
    {
        for (var index = 0; index < Notes; index++)
        {
            await NoteStateSeed.NoteAsync(accountId, $"Note {index}");
        }
    }

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, string body) =>
        client.PostAsync(BulkPath, new StringContent(body, Encoding.UTF8, JsonMediaType));

    private static async Task<int> DoneAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await context.MessageNotes.CountAsync(note => note.DoneUtc != null);
    }

    private static async Task<DateTime?> DoneUtcAsync(Guid messageRefId)
    {
        await using var context = TestDatabase.CreateContext();
        return await context.MessageNotes.Where(note => note.MessageRefId == messageRefId).Select(note => note.DoneUtc).SingleAsync();
    }
}
