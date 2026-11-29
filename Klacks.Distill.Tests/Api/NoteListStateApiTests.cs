// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text.Json;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Tests.Integration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The note list by state: open by default, an unknown state or a received-before that is no instant is refused, and every item
/// carries its state, reason and facts. The application's clock is pinned a few days after the seeded notes, so the retention purge
/// (on by default) never hides them.
/// </summary>
[TestFixture]
public class NoteListStateApiTests
{
    private const string NotesPath = "/api/notes";
    private const string ErrorsProperty = "errors";

    private static readonly DateTime Marked = new(2026, 11, 28, 9, 0, 0, DateTimeKind.Utc);
    private static readonly DateTimeOffset ListedAt = new(2026, 11, 28, 10, 0, 0, TimeSpan.Zero);

    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _factory = new DistillApiFactory(services => services.AddSingleton<TimeProvider>(new AdjustableTimeProvider(ListedAt)));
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
    public async Task The_default_list_leaves_done_notes_out_and_the_done_tab_shows_them()
    {
        var accountId = await NoteStateSeed.AccountAsync();
        await NoteStateSeed.NoteAsync(accountId, "Open one");
        await NoteStateSeed.NoteAsync(accountId, "Done one", facts: note => note.DoneUtc = Marked);

        var open = await ListAsync(NotesPath);
        var done = await ListAsync($"{NotesPath}?state=Done");
        var all = await ListAsync($"{NotesPath}?state=All");

        Subjects(open).ShouldBe(["Open one"]);
        open.GetProperty("totalCount").GetInt32().ShouldBe(1);
        Subjects(done).ShouldBe(["Done one"]);
        all.GetProperty("totalCount").GetInt32().ShouldBe(2);
    }

    [Test]
    public async Task A_listed_note_carries_its_state_its_reason_and_its_facts()
    {
        var accountId = await NoteStateSeed.AccountAsync();
        await NoteStateSeed.NoteAsync(accountId, facts: note => note.DoneUtc = Marked);

        var item = (await ListAsync($"{NotesPath}?state=Done")).GetProperty("items")[0];

        item.GetProperty("state").GetString().ShouldBe(nameof(NoteState.Done));
        item.GetProperty("stateReason").GetString().ShouldBe(nameof(NoteStateReason.DoneByYou));
        item.GetProperty("doneUtc").GetDateTime().ToUniversalTime().ShouldBe(Marked);
        item.GetProperty("keptOpenUtc").ValueKind.ShouldBe(JsonValueKind.Null);
        item.GetProperty("sourceReadState").GetString().ShouldBe(nameof(SourceReadState.Unknown));
        item.GetProperty("sourceReadUtc").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task An_open_note_has_no_reason()
    {
        var accountId = await NoteStateSeed.AccountAsync();
        await NoteStateSeed.NoteAsync(accountId);

        var item = (await ListAsync(NotesPath)).GetProperty("items")[0];

        item.GetProperty("state").GetString().ShouldBe(nameof(NoteState.Open));
        item.GetProperty("stateReason").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [TestCase("Bogus")]
    [TestCase("7")]
    public async Task An_unknown_state_is_refused_with_the_key_State(string state)
    {
        var response = await _client.GetAsync($"{NotesPath}?state={state}");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        ErrorKeys(await response.Content.ReadAsStringAsync()).ShouldContain("State");
    }

    [Test]
    public async Task A_received_before_that_is_not_an_instant_is_refused_with_its_key()
    {
        var response = await _client.GetAsync($"{NotesPath}?receivedBefore=yesterday");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        ErrorKeys(await response.Content.ReadAsStringAsync()).ShouldContain("ReceivedBefore");
    }

    [Test]
    public async Task Received_before_keeps_only_notes_received_strictly_before_the_instant()
    {
        var accountId = await NoteStateSeed.AccountAsync();
        await NoteStateSeed.NoteAsync(accountId, "Older", NoteStateSeed.Received);
        await NoteStateSeed.NoteAsync(accountId, "At the cut", NoteStateSeed.Received.AddDays(1));

        var page = await ListAsync($"{NotesPath}?receivedBefore={Uri.EscapeDataString("2026-11-21T09:00:00+01:00")}");

        Subjects(page).ShouldBe(["Older"]);
    }

    private async Task<JsonElement> ListAsync(string path)
    {
        var response = await _client.GetAsync(path);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
    }

    private static List<string?> Subjects(JsonElement page) =>
        page.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("subject").GetString()).ToList();

    private static List<string> ErrorKeys(string body) =>
        JsonDocument.Parse(body).RootElement.GetProperty(ErrorsProperty).EnumerateObject().Select(property => property.Name).ToList();
}
