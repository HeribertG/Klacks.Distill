// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Klacks.Distill.Tests.Integration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The note language follows the UI language the web UI reports (owner decision 2026-12-10: notes in the owner's language) until the
/// owner chose a note language himself; the budget card that sends the effective language back chooses nothing.
/// </summary>
[TestFixture]
public class NoteLanguageFollowApiTests
{
    private const string SettingsPath = "/api/settings";
    private const string FollowPath = "/api/settings/note-language/ui-language";
    private const string LanguageProperty = "noteLanguage";
    private const string BudgetProperty = "dailyTokenBudget";
    private const string German = "de";
    private const string French = "fr";
    private const string Italian = "it";
    private const int Budget = 12_345;

    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _factory = new DistillApiFactory();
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
    public async Task Without_stored_settings_the_note_language_becomes_the_ui_language()
    {
        (await FollowAsync(German)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await LanguageAsync()).ShouldBe(German);
    }

    [Test]
    public async Task A_followed_language_keeps_following_the_next_ui_language()
    {
        await FollowAsync(German);
        await FollowAsync(French);

        (await LanguageAsync()).ShouldBe(French);
    }

    [Test]
    public async Task Sending_the_effective_language_back_with_a_new_budget_chooses_nothing()
    {
        await FollowAsync(German);
        (await _client.PutAsJsonAsync(SettingsPath, new { noteLanguage = German, dailyTokenBudget = Budget })).EnsureSuccessStatusCode();

        await FollowAsync(French);

        (await LanguageAsync()).ShouldBe(French);
        (await SettingsAsync()).GetProperty(BudgetProperty).GetInt32().ShouldBe(Budget);
    }

    [Test]
    public async Task A_different_language_in_the_settings_is_the_owners_choice_and_stays()
    {
        await FollowAsync(German);
        (await _client.PutAsJsonAsync(SettingsPath, new { noteLanguage = Italian, dailyTokenBudget = Budget })).EnsureSuccessStatusCode();

        (await FollowAsync(French)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await LanguageAsync()).ShouldBe(Italian);
    }

    [Test]
    public async Task A_language_the_assistant_set_stays()
    {
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<IMediator>().Send(new SetNoteLanguageCommand(Italian), CancellationToken.None);
        }

        await FollowAsync(German);

        (await LanguageAsync()).ShouldBe(Italian);
    }

    [TestCase("deutsch bitte")]
    [TestCase("")]
    [TestCase("abc-defghijkl")]
    public async Task A_value_that_is_no_short_language_code_is_refused(string language)
    {
        (await FollowAsync(language)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    private Task<HttpResponseMessage> FollowAsync(string language) => _client.PutAsJsonAsync(FollowPath, new { language });

    private async Task<string?> LanguageAsync() => (await SettingsAsync()).GetProperty(LanguageProperty).GetString();

    private async Task<JsonElement> SettingsAsync() => await _client.GetFromJsonAsync<JsonElement>(SettingsPath);
}
