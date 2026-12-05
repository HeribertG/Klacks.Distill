// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// "Mark all shown done": 200 with the number when the set of the notes created up to the list time is still exactly the set the
/// counts answered for (its count and its digest), 409 when it is not, 400 for every malformed body, another tab, a missing or
/// invalid list time or digest, 401 without a session, 403 without the request header, and nothing marked in every refused case. The
/// list time and the digests come from <c>GET /api/notes/counts</c> on a test clock that stands a fraction of a millisecond after a
/// whole second, so the cut to whole milliseconds shows. The swap tests change the set without changing its size: a note enters the
/// tab while another leaves it, through the owner's own routes, an account rename under a search, or a late commit.
/// </summary>
[TestFixture]
public class NoteBulkDoneApiTests
{
    private const string BulkPath = "/api/notes/done";
    private const string CountsPath = "/api/notes/counts";
    private const string SourceAccountsPath = "/api/source-accounts";
    private const string JsonMediaType = "application/json";
    private const string ListedAtProperty = "listedAtUtc";
    private const string DigestProperty = "digest";
    private const string OpenDigestProperty = "openDigest";
    private const string SteppedBackDigestProperty = "steppedBackDigest";
    private const string ListedAtKey = "ListedAtUtc";
    private const string DigestKey = "Digest";
    private const string WholeSecondUtcFormat = "yyyy-MM-dd'T'HH:mm:ss'Z'";
    private const string PlusOneHourFormat = "yyyy-MM-dd'T'HH:mm:ss.fff'+01:00'";
    private const string RoundTripFormat = "O";
    private const string OpenTab = "Open";
    private const string SteppedBackTab = "SteppedBack";
    private const string IdSeparator = ",";
    private const string SearchedName = "Alpha";
    private const string OtherName = "Beta";
    private const string RenamedName = "Gamma";
    private const string DigestPattern = "^[0-9a-f]{32}$";
    private const int Notes = 3;
    private const int Backlog = 20;
    private const long SubMillisecondTicks = 4_567;

    private static readonly DateTimeOffset Start = new DateTimeOffset(2026, 11, 28, 9, 0, 0, TimeSpan.Zero).AddTicks(SubMillisecondTicks);

    private static readonly string EmptySetDigest = Md5Hex(string.Empty);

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
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.EndSessionsAsync();
        await DistillApiFactory.SignInAsync(_client);
    }

    [Test]
    public async Task Marking_all_shown_answers_200_with_the_number_and_empties_the_open_tab()
    {
        await SeedAsync(await NoteStateSeed.AccountAsync());
        var counts = await CountsAsync();

        var response = await PostAsync(_client, Body(OpenTab, Notes, counts.ListedAtUtc, counts.OpenDigest));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("marked").GetInt32().ShouldBe(Notes);
        (await DoneAsync()).ShouldBe(Notes);
    }

    [Test]
    public async Task A_count_that_differs_from_the_tab_is_409_without_detail_and_marks_nothing()
    {
        await SeedAsync(await NoteStateSeed.AccountAsync());
        var counts = await CountsAsync();

        var response = await PostAsync(_client, Body(OpenTab, Notes - 1, counts.ListedAtUtc, counts.OpenDigest));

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
        var counts = await CountsAsync($"?accountId={shown}");

        var response = await PostAsync(
            _client,
            $"{{\"filter\":{{\"state\":\"Open\",\"accountId\":\"{shown}\"}},\"count\":{Notes},\"listedAtUtc\":\"{counts.ListedAtUtc}\",\"digest\":\"{counts.OpenDigest}\"}}");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await DoneAsync()).ShouldBe(Notes);
    }

    [Test]
    public async Task The_largest_allowed_count_is_a_number_the_route_accepts()
    {
        await SeedAsync(await NoteStateSeed.AccountAsync());
        var counts = await CountsAsync();

        var response = await PostAsync(_client, Body(OpenTab, NoteStateLimits.MaxBulkDoneCount, counts.ListedAtUtc, counts.OpenDigest));

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task The_counts_answer_their_list_time_cut_down_to_whole_milliseconds()
    {
        var now = _clock.GetUtcNow().UtcDateTime;

        var listedAt = (await CountsAsync()).ListedAtUtc;

        listedAt.ShouldBe(now.AddTicks(-SubMillisecondTicks).ToString(WholeSecondUtcFormat));
    }

    [Test]
    public async Task A_note_left_and_another_arrived_after_the_counts_is_409_and_fresh_counts_mark_exactly_the_notes_listed()
    {
        var accountId = await NoteStateSeed.AccountAsync();
        var backlog = await NoteStateSeed.NotesAsync(accountId, Enumerable.Range(0, Backlog)
            .Select(index => ($"Backlog {index}", NoteStateSeed.Received, (Action<MessageNote>?)null))
            .ToList());
        var first = await CountsAsync();
        first.Open.ShouldBe(Backlog);
        (await _client.PutAsync($"/api/notes/{backlog[0]}/done", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        _clock.Advance(TimeSpan.FromMinutes(1));
        var arrived = await NewNoteAsync(accountId, "Arrived after the first counts");

        var stale = await PostAsync(_client, Body(OpenTab, Backlog, first.ListedAtUtc, first.OpenDigest));

        stale.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await DoneUtcAsync(arrived)).ShouldBeNull();
        (await DoneAsync()).ShouldBe(1);

        _clock.Advance(TimeSpan.FromMinutes(1));
        var fresh = await CountsAsync();
        fresh.Open.ShouldBe(Backlog);
        _clock.Advance(TimeSpan.FromMinutes(1));
        var newest = await NewNoteAsync(accountId, "Arrived after the fresh counts");

        var marked = await PostAsync(_client, Body(OpenTab, Backlog, fresh.ListedAtUtc, fresh.OpenDigest));

        marked.StatusCode.ShouldBe(HttpStatusCode.OK);
        JsonDocument.Parse(await marked.Content.ReadAsStringAsync()).RootElement.GetProperty("marked").GetInt32().ShouldBe(Backlog);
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

        var counts = await CountsAsync();
        var response = await PostAsync(_client, Body(OpenTab, counts.Open, counts.ListedAtUtc, counts.OpenDigest));

        counts.Open.ShouldBe(2);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await DoneUtcAsync(before)).ShouldNotBeNull();
        (await DoneUtcAsync(at)).ShouldNotBeNull();
        (await DoneUtcAsync(after)).ShouldBeNull();
    }

    [Test]
    public async Task A_stepped_back_note_kept_open_while_an_open_note_was_done_elsewhere_is_409_and_marks_nothing()
    {
        var accountId = await NoteStateSeed.AccountAsync();
        var open = await SeedAsync(accountId);
        var steppedBack = await NoteStateSeed.NoteAsync(accountId, "Read there", facts: ReadThere);
        var counts = await CountsAsync();
        counts.Open.ShouldBe(Notes);
        counts.SteppedBack.ShouldBe(1);
        (await _client.PutAsync($"/api/notes/{steppedBack}/kept-open", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await _client.PutAsync($"/api/notes/{open[0]}/done", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var response = await PostAsync(_client, Body(OpenTab, Notes, counts.ListedAtUtc, counts.OpenDigest));

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await DoneUtcAsync(steppedBack)).ShouldBeNull();
        (await DoneAsync()).ShouldBe(1);
    }

    [Test]
    public async Task A_done_note_reopened_while_an_open_note_was_done_elsewhere_is_409_and_marks_nothing()
    {
        var accountId = await NoteStateSeed.AccountAsync();
        var open = await SeedAsync(accountId);
        var reopened = await NoteStateSeed.NoteAsync(accountId, "Done before", facts: note => note.DoneUtc = NoteStateSeed.Received);
        var counts = await CountsAsync();
        counts.Open.ShouldBe(Notes);
        (await _client.DeleteAsync($"/api/notes/{reopened}/done")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await _client.PutAsync($"/api/notes/{open[0]}/done", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var response = await PostAsync(_client, Body(OpenTab, Notes, counts.ListedAtUtc, counts.OpenDigest));

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await DoneUtcAsync(reopened)).ShouldBeNull();
        (await DoneAsync()).ShouldBe(1);
    }

    [Test]
    public async Task Renaming_accounts_under_a_search_that_swaps_the_matching_note_is_409_and_marks_nothing()
    {
        var shownAccount = await NoteStateSeed.AccountAsync();
        var otherAccount = await NoteStateSeed.AccountAsync();
        await RenameAsync(shownAccount, SearchedName);
        await RenameAsync(otherAccount, OtherName);
        var shown = await NoteStateSeed.NoteAsync(shownAccount);
        var other = await NoteStateSeed.NoteAsync(otherAccount);
        var counts = await CountsAsync($"?search={SearchedName}");
        counts.Open.ShouldBe(1);
        await RenameAsync(shownAccount, RenamedName);
        await RenameAsync(otherAccount, SearchedName);

        var response = await PostAsync(
            _client,
            $"{{\"filter\":{{\"state\":\"Open\",\"search\":\"{SearchedName}\"}},\"count\":1,\"listedAtUtc\":\"{counts.ListedAtUtc}\",\"digest\":{Json(counts.OpenDigest)}}}");

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await DoneUtcAsync(other)).ShouldBeNull();
        (await DoneUtcAsync(shown)).ShouldBeNull();
        (await DoneAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_note_stamped_before_the_list_time_but_saved_after_the_counts_while_another_left_is_409_and_marks_nothing()
    {
        var accountId = await NoteStateSeed.AccountAsync();
        var open = await SeedAsync(accountId);
        var counts = await CountsAsync();
        var listedAt = DateTime.Parse(counts.ListedAtUtc, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal);
        var late = await NoteStateSeed.NoteAsync(
            accountId, "Committed late", facts: note => note.CreatedUtc = listedAt.AddTicks(-TimeSpan.TicksPerMillisecond));
        (await _client.PutAsync($"/api/notes/{open[0]}/done", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var response = await PostAsync(_client, Body(OpenTab, Notes, counts.ListedAtUtc, counts.OpenDigest));

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await DoneUtcAsync(late)).ShouldBeNull();
        (await DoneAsync()).ShouldBe(1);
    }

    [Test]
    public async Task The_digest_of_the_other_tab_is_409_and_marks_nothing()
    {
        var accountId = await NoteStateSeed.AccountAsync();
        await SeedAsync(accountId);
        await NoteStateSeed.NoteAsync(accountId, "Read there", facts: ReadThere);
        var counts = await CountsAsync();

        var response = await PostAsync(_client, Body(OpenTab, Notes, counts.ListedAtUtc, counts.SteppedBackDigest));

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await DoneAsync()).ShouldBe(0);
    }

    [Test]
    public async Task The_stepped_back_tab_is_marked_with_its_own_digest()
    {
        var accountId = await NoteStateSeed.AccountAsync();
        await SeedAsync(accountId);
        var steppedBack = await NoteStateSeed.NoteAsync(accountId, "Read there", facts: ReadThere);
        var counts = await CountsAsync();

        var response = await PostAsync(_client, Body(SteppedBackTab, 1, counts.ListedAtUtc, counts.SteppedBackDigest));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await DoneUtcAsync(steppedBack)).ShouldNotBeNull();
        (await DoneAsync()).ShouldBe(1);
    }

    [Test]
    public async Task The_digest_is_the_same_for_the_same_set_and_the_md5_of_the_ordered_note_ids()
    {
        var accountId = await NoteStateSeed.AccountAsync();
        await NoteStateSeed.NotesAsync(accountId, Enumerable.Range(0, Backlog)
            .Select(index => ($"Backlog {index}", NoteStateSeed.Received, (Action<MessageNote>?)null))
            .ToList());
        await NoteStateSeed.NoteAsync(accountId, "Done before", facts: note => note.DoneUtc = NoteStateSeed.Received);

        var first = await CountsAsync();
        _clock.Advance(TimeSpan.FromMinutes(1));
        var second = await CountsAsync();

        first.OpenDigest.ShouldNotBeNull();
        first.OpenDigest.ShouldMatch(DigestPattern);
        second.OpenDigest.ShouldBe(first.OpenDigest);
        first.OpenDigest.ShouldBe(Md5Hex(string.Join(IdSeparator, await OpenNoteIdsInUuidOrderAsync())));
        first.SteppedBackDigest.ShouldBe(EmptySetDigest);
    }

    [Test]
    public async Task An_empty_tab_has_the_digest_of_the_empty_set()
    {
        var counts = await CountsAsync();

        counts.Open.ShouldBe(0);
        counts.OpenDigest.ShouldBe(EmptySetDigest);
        counts.SteppedBackDigest.ShouldBe(EmptySetDigest);
    }

    [Test]
    public async Task A_list_time_with_an_offset_is_the_same_instant()
    {
        await SeedAsync(await NoteStateSeed.AccountAsync());
        var counts = await CountsAsync();
        var listedAt = _clock.GetUtcNow().UtcDateTime.AddTicks(-SubMillisecondTicks).AddHours(1);

        var response = await PostAsync(_client, Body(OpenTab, Notes, listedAt.ToString(PlusOneHourFormat), counts.OpenDigest));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await DoneAsync()).ShouldBe(Notes);
    }

    [Test]
    public async Task A_list_time_up_to_the_tolerance_after_the_server_time_is_accepted()
    {
        await SeedAsync(await NoteStateSeed.AccountAsync());
        var counts = await CountsAsync();
        var aheadUtc = _clock.GetUtcNow().UtcDateTime.AddSeconds(NoteStateLimits.MaxListedAtAheadSeconds);

        var response = await PostAsync(_client, Body(OpenTab, Notes, aheadUtc.ToString(RoundTripFormat), counts.OpenDigest));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task A_list_time_beyond_the_tolerance_after_the_server_time_is_400_and_marks_nothing()
    {
        await SeedAsync(await NoteStateSeed.AccountAsync());
        var counts = await CountsAsync();
        var aheadUtc = _clock.GetUtcNow().UtcDateTime.AddSeconds(NoteStateLimits.MaxListedAtAheadSeconds).AddTicks(TimeSpan.TicksPerMillisecond);

        var response = await PostAsync(_client, Body(OpenTab, Notes, aheadUtc.ToString(RoundTripFormat), counts.OpenDigest));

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
        var withDigest = JsonNode.Parse(body)!.AsObject();
        withDigest[DigestProperty] = (await CountsAsync()).OpenDigest;

        var response = await PostAsync(_client, withDigest.ToJsonString());

        await ShouldBeBadRequestWithKeyAsync(response, key);
        (await DoneAsync()).ShouldBe(0);
    }

    [TestCase("{\"filter\":{\"state\":\"Open\"},\"count\":3}", DigestKey)]
    [TestCase("{\"filter\":{\"state\":\"Open\"},\"count\":3,\"digest\":null}", DigestKey)]
    [TestCase("{\"filter\":{\"state\":\"Open\"},\"count\":3,\"digest\":\"\"}", DigestKey)]
    [TestCase("{\"filter\":{\"state\":\"Open\"},\"count\":3,\"digest\":\"   \"}", DigestKey)]
    [TestCase("{\"filter\":{\"state\":\"Open\"},\"count\":3,\"digest\":\"xyz\"}", DigestKey)]
    [TestCase("{\"filter\":{\"state\":\"Open\"},\"count\":3,\"digest\":\"d41d8cd98f00b204e9800998ecf8427\"}", DigestKey)]
    [TestCase("{\"filter\":{\"state\":\"Open\"},\"count\":3,\"digest\":\"d41d8cd98f00b204e9800998ecf8427e0\"}", DigestKey)]
    [TestCase("{\"filter\":{\"state\":\"Open\"},\"count\":3,\"digest\":\"D41D8CD98F00B204E9800998ECF8427E\"}", DigestKey)]
    [TestCase("{\"filter\":{\"state\":\"Open\"},\"count\":3,\"digest\":\"g41d8cd98f00b204e9800998ecf8427e\"}", DigestKey)]
    [TestCase("{\"filter\":{\"state\":\"Open\"},\"count\":3,\"digest\":12345}", "$.digest")]
    public async Task A_missing_or_malformed_digest_is_400_and_marks_nothing(string body, string key)
    {
        await SeedAsync(await NoteStateSeed.AccountAsync());
        var withListedAt = JsonNode.Parse(body)!.AsObject();
        withListedAt[ListedAtProperty] = (await CountsAsync()).ListedAtUtc;

        var response = await PostAsync(_client, withListedAt.ToJsonString());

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
        var counts = await CountsAsync();
        var withListedAt = JsonNode.Parse(body)!.AsObject();
        withListedAt[ListedAtProperty] = counts.ListedAtUtc;
        withListedAt[DigestProperty] = counts.OpenDigest;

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
        var counts = await CountsAsync();
        var body = Body(OpenTab, Notes, counts.ListedAtUtc, counts.OpenDigest);

        (await PostAsync(anonymous, body)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await PostAsync(unguarded, body)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await DoneAsync()).ShouldBe(0);
    }

    private static string Body(string state, int count, string listedAtUtc, string? digest) =>
        $"{{\"filter\":{{\"state\":\"{state}\"}},\"count\":{count},\"listedAtUtc\":\"{listedAtUtc}\",\"digest\":{Json(digest)}}}";

    private static string Json(string? value) => JsonSerializer.Serialize(value);

    private static void ReadThere(MessageNote note)
    {
        note.SourceReadState = SourceReadState.Read;
        note.SourceReadUtc = NoteStateSeed.Received;
    }

    private static string Md5Hex(string text) =>
        Convert.ToHexStringLower(MD5.HashData(Encoding.UTF8.GetBytes(text)));

    private static async Task ShouldBeBadRequestWithKeyAsync(HttpResponseMessage response, string key)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("errors")
            .EnumerateObject().Select(property => property.Name).ShouldContain(key);
    }

    private async Task<(int Open, int SteppedBack, string ListedAtUtc, string? OpenDigest, string? SteppedBackDigest)> CountsAsync(
        string query = "")
    {
        var root = JsonDocument.Parse(await _client.GetStringAsync(CountsPath + query)).RootElement;
        return (
            root.GetProperty("open").GetInt32(),
            root.GetProperty("steppedBack").GetInt32(),
            root.GetProperty(ListedAtProperty).GetString()!,
            OptionalString(root, OpenDigestProperty),
            OptionalString(root, SteppedBackDigestProperty));
    }

    private static string? OptionalString(JsonElement root, string property) =>
        root.TryGetProperty(property, out var value) ? value.GetString() : null;

    private async Task RenameAsync(Guid accountId, string displayName) =>
        (await _client.PutAsJsonAsync($"{SourceAccountsPath}/{accountId}/display-name", new { displayName }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

    private async Task<Guid> NewNoteAsync(Guid accountId, string subject)
    {
        var createdUtc = _clock.GetUtcNow().UtcDateTime;
        return await NoteStateSeed.NoteAsync(accountId, subject, NoteStateSeed.Received, note => note.CreatedUtc = createdUtc);
    }

    private static async Task<List<Guid>> SeedAsync(Guid accountId)
    {
        var ids = new List<Guid>();
        for (var index = 0; index < Notes; index++)
        {
            ids.Add(await NoteStateSeed.NoteAsync(accountId, $"Note {index}"));
        }

        return ids;
    }

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, string body) =>
        client.PostAsync(BulkPath, new StringContent(body, Encoding.UTF8, JsonMediaType));

    private static async Task<int> DoneAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await context.MessageNotes.CountAsync(note => note.DoneUtc != null);
    }

    private static async Task<IReadOnlyList<string>> OpenNoteIdsInUuidOrderAsync()
    {
        await using var context = TestDatabase.CreateContext();
        var ids = await context.MessageNotes.Where(note => note.DoneUtc == null).Select(note => note.Id).ToListAsync();
        return ids.Select(id => id.ToString()).Order(StringComparer.Ordinal).ToList();
    }

    private static async Task<DateTime?> DoneUtcAsync(Guid messageRefId)
    {
        await using var context = TestDatabase.CreateContext();
        return await context.MessageNotes.Where(note => note.MessageRefId == messageRefId).Select(note => note.DoneUtc).SingleAsync();
    }
}
