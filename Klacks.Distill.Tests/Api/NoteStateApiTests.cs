// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text.Json;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The four single-note routes and the counts: 204 with an empty body (also when nothing changed; the new state shows in the list and
/// the counts), 404 for an unknown note, 401 without a session, 403 without the request header, the first time kept across tabs, and no read route that changes a
/// fact.
/// </summary>
[TestFixture]
public class NoteStateApiTests
{
    private const string NotesPath = "/api/notes";
    private const string CountsPath = "/api/notes/counts";
    private const int ParallelRequests = 8;

    private static readonly DateTimeOffset Start = new(2026, 11, 28, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTime Seen = new(2026, 11, 28, 7, 0, 0, DateTimeKind.Utc);

    private AdjustableTimeProvider _clock = null!;
    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.EndSessionsAsync();
        _clock = new AdjustableTimeProvider(Start);
        _factory = new DistillApiFactory(services => services.AddSingleton<TimeProvider>(_clock));
        _client = await _factory.CreateSignedInClientAsync();
    }

    [TearDown]
    public void TearDown()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Test]
    public async Task Done_answers_204_and_moves_the_note_out_of_the_open_list()
    {
        var id = await NoteStateSeed.NoteAsync(await NoteStateSeed.AccountAsync());

        var response = await _client.PutAsync(DonePath(id), null);

        await ShouldBeNoContentAsync(response);
        (await ListedStateAsync(id)).ShouldBe((nameof(NoteState.Done), nameof(NoteStateReason.DoneByYou)));
        (await TotalAsync(NotesPath)).ShouldBe(0);
        (await TotalAsync($"{NotesPath}?state=Done")).ShouldBe(1);
        (await CountsAsync()).ShouldBe((0, 0, 1));
        (await StoredAsync(id)).DoneUtc.ShouldBe(Start.UtcDateTime);
    }

    [Test]
    public async Task A_second_done_answers_204_again_and_keeps_the_first_time()
    {
        var id = await NoteStateSeed.NoteAsync(await NoteStateSeed.AccountAsync());
        await ShouldBeNoContentAsync(await _client.PutAsync(DonePath(id), null));
        _clock.Advance(TimeSpan.FromHours(1));

        await ShouldBeNoContentAsync(await _client.PutAsync(DonePath(id), null));

        (await StoredAsync(id)).DoneUtc.ShouldBe(Start.UtcDateTime);
    }

    [Test]
    public async Task Reopen_clears_only_done_and_answers_204_also_when_the_note_is_not_done()
    {
        var id = await NoteStateSeed.NoteAsync(await NoteStateSeed.AccountAsync(), facts: note =>
        {
            note.DoneUtc = Seen;
            note.KeptOpenUtc = Seen;
        });

        await ShouldBeNoContentAsync(await _client.DeleteAsync(DonePath(id)));
        await ShouldBeNoContentAsync(await _client.DeleteAsync(DonePath(id)));

        var note = await StoredAsync(id);
        (note.DoneUtc, note.KeptOpenUtc).ShouldBe((null, Seen));
        (await ListedStateAsync(id)).ShouldBe((nameof(NoteState.Open), nameof(NoteStateReason.KeptOpenByYou)));
    }

    [Test]
    public async Task Keep_open_and_release_are_idempotent_and_keep_the_first_time()
    {
        var id = await NoteStateSeed.NoteAsync(await NoteStateSeed.AccountAsync());

        await ShouldBeNoContentAsync(await _client.PutAsync(KeptOpenPath(id), null));
        _clock.Advance(TimeSpan.FromHours(1));
        await ShouldBeNoContentAsync(await _client.PutAsync(KeptOpenPath(id), null));
        (await StoredAsync(id)).KeptOpenUtc.ShouldBe(Start.UtcDateTime);
        (await ListedStateAsync(id)).ShouldBe((nameof(NoteState.Open), nameof(NoteStateReason.KeptOpenByYou)));

        await ShouldBeNoContentAsync(await _client.DeleteAsync(KeptOpenPath(id)));
        await ShouldBeNoContentAsync(await _client.DeleteAsync(KeptOpenPath(id)));
        (await StoredAsync(id)).KeptOpenUtc.ShouldBeNull();
        (await ListedStateAsync(id)).ShouldBe((nameof(NoteState.Open), null));
    }

    [Test]
    public async Task Reopening_a_done_note_read_in_its_source_brings_it_back_to_open_by_keeping_it_open()
    {
        var id = await NoteStateSeed.NoteAsync(await NoteStateSeed.AccountAsync(), facts: note =>
        {
            note.DoneUtc = Seen;
            note.SourceReadState = SourceReadState.Read;
            note.SourceReadUtc = Seen;
        });

        await ShouldBeNoContentAsync(await _client.DeleteAsync(DonePath(id)));
        (await CountsAsync()).ShouldBe((1, 0, 0));
        (await ListedStateAsync(id)).ShouldBe((nameof(NoteState.Open), nameof(NoteStateReason.KeptOpenByYou)));
        await ShouldBeNoContentAsync(await _client.DeleteAsync(KeptOpenPath(id)));
        (await CountsAsync()).ShouldBe((0, 1, 1));
        (await ListedStateAsync(id)).ShouldBe((nameof(NoteState.SteppedBack), nameof(NoteStateReason.ReadInSource)));
    }

    [Test]
    public async Task Reopening_a_done_note_not_read_in_its_source_does_not_keep_it_open()
    {
        var id = await NoteStateSeed.NoteAsync(await NoteStateSeed.AccountAsync(), facts: note => note.DoneUtc = Seen);

        await ShouldBeNoContentAsync(await _client.DeleteAsync(DonePath(id)));

        (await ListedStateAsync(id)).ShouldBe((nameof(NoteState.Open), null));
    }

    [Test]
    public async Task The_undo_of_done_on_an_open_read_note_held_by_a_task_restores_it_without_keeping_it_open()
    {
        var id = await NoteStateSeed.NoteAsync(await NoteStateSeed.AccountAsync(), facts: note =>
        {
            note.ExpectedAction = "Offerte prüfen";
            note.SourceReadState = SourceReadState.Read;
            note.SourceReadUtc = Seen;
        });
        (await ListedStateAsync(id)).ShouldBe((nameof(NoteState.Open), nameof(NoteStateReason.HeldByAction)));

        await ShouldBeNoContentAsync(await _client.PutAsync(DonePath(id), null));
        await ShouldBeNoContentAsync(await _client.DeleteAsync(UndoDonePath(id)));

        (await ListedStateAsync(id)).ShouldBe((nameof(NoteState.Open), nameof(NoteStateReason.HeldByAction)));
        var stored = await StoredAsync(id);
        (stored.DoneUtc, stored.KeptOpenUtc).ShouldBe((null, null));
    }

    [TestCase(SourceReadState.Read, nameof(NoteStateReason.ReadInSource))]
    [TestCase(SourceReadState.Gone, nameof(NoteStateReason.GoneFromInbox))]
    public async Task The_undo_of_done_on_a_read_or_moved_note_brings_it_back_under_done_with_its_mark(
        SourceReadState readState, string reason)
    {
        var id = await NoteStateSeed.NoteAsync(await NoteStateSeed.AccountAsync(), facts: note =>
        {
            note.SourceReadState = readState;
            note.SourceReadUtc = Seen;
        });
        (await ListedStateAsync(id)).ShouldBe((nameof(NoteState.SteppedBack), reason));

        await ShouldBeNoContentAsync(await _client.PutAsync(DonePath(id), null));
        await ShouldBeNoContentAsync(await _client.DeleteAsync(UndoDonePath(id)));

        (await ListedStateAsync(id)).ShouldBe((nameof(NoteState.SteppedBack), reason));
        (await StoredAsync(id)).KeptOpenUtc.ShouldBeNull();
    }

    [TestCase("PUT", "done")]
    [TestCase("DELETE", "done")]
    [TestCase("PUT", "kept-open")]
    [TestCase("DELETE", "kept-open")]
    public async Task Every_fact_route_is_404_for_an_unknown_id_and_for_a_reference_without_a_note(string method, string fact)
    {
        var accountId = await NoteStateSeed.AccountAsync();
        var withoutNote = await NoteStateSeed.RefWithoutNoteAsync(accountId);
        var skipped = await NoteStateSeed.SkippedMailRefAsync(accountId);

        var unknown = Guid.NewGuid();
        await ShouldBeNotFoundWithoutDetailAsync(await SendAsync(_client, method, $"{NotesPath}/{unknown}/{fact}"), unknown);
        await ShouldBeNotFoundWithoutDetailAsync(await SendAsync(_client, method, $"{NotesPath}/{withoutNote}/{fact}"), withoutNote);
        await ShouldBeNotFoundWithoutDetailAsync(await SendAsync(_client, method, $"{NotesPath}/{skipped}/{fact}"), skipped);

        await using var context = TestDatabase.CreateContext();
        (await context.MessageNotes.CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_note_of_a_removed_account_is_404_on_every_fact_route()
    {
        var accountId = await NoteStateSeed.AccountAsync();
        var id = await NoteStateSeed.NoteAsync(accountId);
        (await _client.DeleteAsync($"/api/source-accounts/{accountId}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await _client.PutAsync(DonePath(id), null)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await _client.DeleteAsync(DonePath(id))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await _client.PutAsync(KeptOpenPath(id), null)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await _client.DeleteAsync(KeptOpenPath(id))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Without_a_session_a_fact_route_is_401_with_an_empty_body_and_changes_nothing()
    {
        var id = await NoteStateSeed.NoteAsync(await NoteStateSeed.AccountAsync());
        using var anonymous = _factory.CreateGuardedClient();

        var response = await anonymous.PutAsync(DonePath(id), null);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await response.Content.ReadAsStringAsync()).ShouldBeEmpty();
        (await StoredAsync(id)).DoneUtc.ShouldBeNull();
    }

    [Test]
    public async Task Without_the_request_header_a_fact_route_is_403_and_changes_nothing()
    {
        var id = await NoteStateSeed.NoteAsync(await NoteStateSeed.AccountAsync());
        using var unguarded = await _factory.CreateSignedInClientAsync(guarded: false);

        var response = await unguarded.PutAsync(DonePath(id), null);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await StoredAsync(id)).DoneUtc.ShouldBeNull();
    }

    [Test]
    public async Task Two_tabs_marking_the_same_note_both_get_204_and_the_first_time_stays()
    {
        var id = await NoteStateSeed.NoteAsync(await NoteStateSeed.AccountAsync());
        using var secondTab = await _factory.CreateSignedInClientAsync();

        await ShouldBeNoContentAsync(await _client.PutAsync(DonePath(id), null));
        _clock.Advance(TimeSpan.FromMinutes(1));
        await ShouldBeNoContentAsync(await secondTab.PutAsync(DonePath(id), null));

        (await StoredAsync(id)).DoneUtc.ShouldBe(Start.UtcDateTime);
    }

    [Test]
    public async Task Eight_parallel_done_requests_all_answer_204_and_leave_one_done_time()
    {
        var id = await NoteStateSeed.NoteAsync(await NoteStateSeed.AccountAsync());

        var answers = await Task.WhenAll(ParallelDoneRequests(id));

        answers.ShouldAllBe(answer => answer.StatusCode == HttpStatusCode.NoContent);
        (await CountsAsync()).ShouldBe((0, 0, 1));
        var first = (await StoredAsync(id)).DoneUtc!.Value;
        first.ShouldBeInRange(Start.UtcDateTime, Start.UtcDateTime.AddMinutes(ParallelRequests));
        _clock.Advance(TimeSpan.FromMinutes(1));

        var later = await Task.WhenAll(ParallelDoneRequests(id));

        later.ShouldAllBe(answer => answer.StatusCode == HttpStatusCode.NoContent);
        (await StoredAsync(id)).DoneUtc.ShouldBe(first);
    }

    private List<Task<HttpResponseMessage>> ParallelDoneRequests(Guid id)
    {
        var requests = new List<Task<HttpResponseMessage>>();
        for (var index = 0; index < ParallelRequests; index++)
        {
            requests.Add(_client.PutAsync(DonePath(id), null));
            _clock.Advance(TimeSpan.FromMinutes(1));
        }

        return requests;
    }

    [Test]
    public async Task No_read_route_changes_a_fact()
    {
        var id = await NoteStateSeed.NoteAsync(await NoteStateSeed.AccountAsync());

        foreach (var path in new[] { NotesPath, $"{NotesPath}?state=All", $"{NotesPath}?state=Done", CountsPath })
        {
            (await _client.GetAsync(path)).StatusCode.ShouldBe(HttpStatusCode.OK, path);
        }

        var note = await StoredAsync(id);
        (note.DoneUtc, note.KeptOpenUtc, note.SourceReadState, note.SourceReadUtc, note.SourceCheckedUtc)
            .ShouldBe((null, null, SourceReadState.Unknown, null, null));
    }

    [TestCase("receivedBefore=yesterday", "ReceivedBefore")]
    [TestCase("receivedBefore=2026-11-21T08:00:00+01:00", "ReceivedBefore")]
    [TestCase("minImportance=9", "MinImportance")]
    [TestCase("search=a%20b%20c%20d%20e%20f", "Search")]
    public async Task The_counts_refuse_what_the_list_refuses(string query, string key)
    {
        var response = await _client.GetAsync($"{CountsPath}?{query}");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("errors")
            .EnumerateObject().Select(property => property.Name).ShouldContain(key);
    }

    [TestCase("receivedBefore=2026-11-20T09:00:00%2B01:00", 0)]
    [TestCase("receivedBefore=2026-11-20T09:00:00.001%2B01:00", 1)]
    [TestCase("receivedBefore=2026-11-20T08:00:00.001Z", 1)]
    public async Task A_percent_encoded_offset_or_z_is_read_as_the_instant_it_names(string query, int open)
    {
        await NoteStateSeed.NoteAsync(await NoteStateSeed.AccountAsync());

        var body = JsonDocument.Parse(await _client.GetStringAsync($"{CountsPath}?{query}")).RootElement;

        body.GetProperty("open").GetInt32().ShouldBe(open);
    }

    private static string DonePath(Guid id) => $"{NotesPath}/{id}/done";

    private static string UndoDonePath(Guid id) => $"{DonePath(id)}?undo=true";

    private static string KeptOpenPath(Guid id) => $"{NotesPath}/{id}/kept-open";

    private static Task<HttpResponseMessage> SendAsync(HttpClient client, string method, string path) =>
        client.SendAsync(new HttpRequestMessage(new HttpMethod(method), path));

    private static async Task ShouldBeNoContentAsync(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await response.Content.ReadAsStringAsync()).ShouldBeEmpty();
    }

    private static async Task ShouldBeNotFoundWithoutDetailAsync(HttpResponseMessage response, Guid id)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var body = await response.Content.ReadAsStringAsync();
        body.ShouldNotContain(id.ToString(), Case.Insensitive);
        var root = JsonDocument.Parse(body).RootElement;
        root.GetProperty("status").GetInt32().ShouldBe((int)HttpStatusCode.NotFound);
        root.TryGetProperty("detail", out _).ShouldBeFalse();
    }

    private async Task<(string? State, string? Reason)> ListedStateAsync(Guid id)
    {
        var items = JsonDocument.Parse(await _client.GetStringAsync($"{NotesPath}?state=All")).RootElement.GetProperty("items");
        var item = items.EnumerateArray().Single(entry => entry.GetProperty("messageRefId").GetGuid() == id);
        var reason = item.GetProperty("stateReason");
        return (item.GetProperty("state").GetString(), reason.ValueKind == JsonValueKind.Null ? null : reason.GetString());
    }

    private async Task<int> TotalAsync(string path) =>
        JsonDocument.Parse(await _client.GetStringAsync(path)).RootElement.GetProperty("totalCount").GetInt32();

    private async Task<(int Open, int SteppedBack, int Done)> CountsAsync()
    {
        var body = JsonDocument.Parse(await _client.GetStringAsync(CountsPath)).RootElement;
        return (body.GetProperty("open").GetInt32(), body.GetProperty("steppedBack").GetInt32(), body.GetProperty("done").GetInt32());
    }

    private static async Task<MessageNote> StoredAsync(Guid messageRefId)
    {
        await using var context = TestDatabase.CreateContext();
        return await context.MessageNotes.AsNoTracking().SingleAsync(note => note.MessageRefId == messageRefId);
    }
}
