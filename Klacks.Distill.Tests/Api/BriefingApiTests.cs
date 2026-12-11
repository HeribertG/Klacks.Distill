// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Tests.Integration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The briefing routes end to end: the offer after the pause, the points with sentence or topic, "seen" with the shown window, and the
/// briefing settings.
/// </summary>
[TestFixture]
public class BriefingApiTests
{
    private const string BriefingPath = "/api/briefing";
    private const string SeenPath = "/api/briefing/seen";
    private const string SettingsPath = "/api/settings/briefing";

    private static readonly DateTimeOffset Now = new(NoteStateSeed.Received.AddHours(2), TimeSpan.Zero);

    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;
    private AdjustableTimeProvider _time = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _time = new AdjustableTimeProvider(Now);
        _factory = new DistillApiFactory(services => services.AddSingleton<TimeProvider>(_time));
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
    public async Task Without_a_mark_new_notes_are_offered_with_their_sentence_or_their_topic()
    {
        var accountId = await NoteStateSeed.AccountAsync();
        var withSentence = await NoteStateSeed.NoteAsync(
            accountId, "One", NoteStateSeed.Received.AddMinutes(10), note => note.Briefing = "Anna asks about Friday.");
        var withoutSentence = await NoteStateSeed.NoteAsync(accountId, "Two", NoteStateSeed.Received.AddMinutes(20));
        await NoteStateSeed.NoteAsync(accountId, "Done", NoteStateSeed.Received.AddMinutes(30), note => note.DoneUtc = NoteStateSeed.Received);

        var briefing = await GetAsync();

        briefing.GetProperty("offered").GetBoolean().ShouldBeTrue();
        briefing.GetProperty("newCount").GetInt32().ShouldBe(2);
        briefing.GetProperty("pauseHours").GetInt32().ShouldBe(BriefingDefaults.PauseHours);
        var points = briefing.GetProperty("points").EnumerateArray().ToList();
        points.Select(point => point.GetProperty("messageRefId").GetGuid()).ShouldBe([withoutSentence, withSentence]);
        points[1].GetProperty("text").GetString().ShouldBe("Anna asks about Friday.");
        points[1].GetProperty("fromSentence").GetBoolean().ShouldBeTrue();
        points[0].GetProperty("text").GetString().ShouldBe("Topic");
        points[0].GetProperty("fromSentence").GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task Seen_with_the_shown_window_ends_the_offer_and_a_note_after_it_stays_new_but_waits_for_the_pause()
    {
        var accountId = await NoteStateSeed.AccountAsync();
        await NoteStateSeed.NoteAsync(accountId, "One", NoteStateSeed.Received.AddMinutes(10));
        var shown = await GetAsync();

        (await _client.PostAsJsonAsync(SeenPath, new { untilUtc = shown.GetProperty("untilUtc").GetDateTime() })).StatusCode
            .ShouldBe(HttpStatusCode.NoContent);
        _time.Advance(TimeSpan.FromMinutes(5));
        await NoteStateSeed.NoteAsync(accountId, "Later", Now.UtcDateTime.AddMinutes(1));

        var soon = await GetAsync();
        soon.GetProperty("offered").GetBoolean().ShouldBeFalse();
        soon.GetProperty("newCount").GetInt32().ShouldBe(1);

        _time.Advance(TimeSpan.FromHours(BriefingDefaults.PauseHours));
        (await GetAsync()).GetProperty("offered").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task Seen_without_a_body_marks_now()
    {
        var accountId = await NoteStateSeed.AccountAsync();
        await NoteStateSeed.NoteAsync(accountId, "One", NoteStateSeed.Received.AddMinutes(10));

        using var request = new HttpRequestMessage(HttpMethod.Post, SeenPath);
        (await _client.SendAsync(request)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var after = await GetAsync();
        after.GetProperty("offered").GetBoolean().ShouldBeFalse();
        after.GetProperty("newCount").GetInt32().ShouldBe(0);
    }

    [Test]
    public async Task Nothing_new_is_never_offered()
    {
        var briefing = await GetAsync();

        briefing.GetProperty("offered").GetBoolean().ShouldBeFalse();
        briefing.GetProperty("newCount").GetInt32().ShouldBe(0);
        briefing.GetProperty("points").GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task The_settings_default_to_the_sentence_on_and_three_hours_and_store_both()
    {
        var defaults = await _client.GetFromJsonAsync<JsonElement>(SettingsPath);
        defaults.GetProperty("sentenceEnabled").GetBoolean().ShouldBeTrue();
        defaults.GetProperty("pauseHours").GetInt32().ShouldBe(BriefingDefaults.PauseHours);

        (await _client.PutAsJsonAsync(SettingsPath, new { sentenceEnabled = false, pauseHours = 6 })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var stored = await _client.GetFromJsonAsync<JsonElement>(SettingsPath);
        stored.GetProperty("sentenceEnabled").GetBoolean().ShouldBeFalse();
        stored.GetProperty("pauseHours").GetInt32().ShouldBe(6);
        (await GetAsync()).GetProperty("pauseHours").GetInt32().ShouldBe(6);
    }

    [TestCase(0)]
    [TestCase(25)]
    public async Task A_pause_out_of_range_is_refused(int hours)
    {
        (await _client.PutAsJsonAsync(SettingsPath, new { sentenceEnabled = true, pauseHours = hours })).StatusCode
            .ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task A_missing_switch_is_refused()
    {
        (await _client.PutAsJsonAsync(SettingsPath, new { pauseHours = 3 })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    private async Task<JsonElement> GetAsync() => await _client.GetFromJsonAsync<JsonElement>(BriefingPath);
}
