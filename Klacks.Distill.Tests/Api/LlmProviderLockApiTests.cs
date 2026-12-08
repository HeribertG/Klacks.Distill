// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Klacks.Distill.Tests.Integration;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The IT lock on the AI provider settings: with it on, every provider write answers 403 with the problem title
/// <c>providerSettingsLocked</c> (a request without a session still gets 401 first), reading and the model update stay allowed and
/// the UI learns about the lock; without the setting nothing is locked.
/// </summary>
[TestFixture]
public class LlmProviderLockApiTests
{
    private const string ProvidersPath = "/api/llm/providers";
    private const string AdministrationPath = "/api/llm/administration";
    private const string LockedTitle = "providerSettingsLocked";
    private const string LockedProperty = "providerSettingsLocked";

    private DistillApiFactory _locked = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _locked = new DistillApiFactory(settings: new Dictionary<string, string?>
        {
            ["Distill:Administration:ProviderSettingsLocked"] = "true",
        });
        _client = await _locked.CreateSignedInClientAsync();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        _client.Dispose();
        _locked.Dispose();
    }

    [Test]
    public async Task Creating_changing_deleting_and_discovering_providers_is_refused_with_403()
    {
        await ShouldBeLockedAsync(await _client.PostAsJsonAsync(ProvidersPath, new
        {
            providerId = "groq", providerName = "Groq", apiKey = "k", requiresApiKey = true,
            baseUrl = "https://api.groq.com/openai/v1", isEnabled = true, priority = 7,
        }));
        await ShouldBeLockedAsync(await _client.PutAsJsonAsync($"{ProvidersPath}/openai", new { apiKey = "k", isEnabled = true }));
        await ShouldBeLockedAsync(await _client.DeleteAsync($"{ProvidersPath}/openai"));
        await ShouldBeLockedAsync(await _client.PostAsJsonAsync($"{ProvidersPath}/discover", new { webSearch = false }));
    }

    [Test]
    public async Task Reading_stays_allowed_and_the_ui_learns_about_the_lock()
    {
        (await _client.GetAsync(ProvidersPath)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = JsonDocument.Parse(await _client.GetStringAsync(AdministrationPath)).RootElement;
        body.GetProperty(LockedProperty).GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task A_request_without_a_session_gets_401_before_the_lock()
    {
        using var anonymous = _locked.CreateGuardedClient();

        (await anonymous.PostAsJsonAsync($"{ProvidersPath}/discover", new { webSearch = false })).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await anonymous.DeleteAsync($"{ProvidersPath}/openai")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [TestCase("/api/llm/providers/openai/models/sync")]
    [TestCase("/api/llm/models/sync")]
    public async Task The_model_update_is_not_refused_by_the_lock(string path)
    {
        var response = await _client.PostAsync(path, null);

        response.StatusCode.ShouldNotBe(HttpStatusCode.Forbidden);
        (await response.Content.ReadAsStringAsync()).ShouldNotContain(LockedTitle);
    }

    [Test]
    public async Task Without_the_setting_nothing_is_locked()
    {
        using var factory = new DistillApiFactory();
        using var client = await factory.CreateSignedInClientAsync();

        var body = JsonDocument.Parse(await client.GetStringAsync(AdministrationPath)).RootElement;

        body.GetProperty(LockedProperty).GetBoolean().ShouldBeFalse();
    }

    private static async Task ShouldBeLockedAsync(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await response.Content.ReadAsStringAsync()).ShouldContain(LockedTitle);
    }
}
