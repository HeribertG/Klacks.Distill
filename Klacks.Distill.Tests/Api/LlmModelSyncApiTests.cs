// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Tests.Integration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The model update and its log through the API, with a fake provider endpoint.
/// </summary>
[TestFixture]
public class LlmModelSyncApiTests
{
    private const string SyncPath = "/api/llm/models/sync";
    private const string LogPath = "/api/llm/models/sync-log";
    private const string ProviderId = "groq";
    private const string OtherProviderId = "other";
    private const string ApiKey = "gsk-sync-api-test-key-77c1";

    private FakeModelEndpointClient _endpoints = null!;
    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _endpoints = new FakeModelEndpointClient();
        _factory = new DistillApiFactory(services =>
        {
            services.RemoveAll<ILlmModelEndpointClient>();
            services.AddSingleton<ILlmModelEndpointClient>(_endpoints);
        });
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
        _endpoints.Lists.Clear();
        _endpoints.Results.Clear();
        _endpoints.TestedModels.Clear();
        _endpoints.ListedProviders.Clear();
        (await _client.PostAsJsonAsync("/api/llm/providers", new
        {
            providerId = ProviderId, providerName = "Groq", apiKey = ApiKey, requiresApiKey = true,
            baseUrl = "https://api.groq.com/openai/v1/", isEnabled = true, priority = 1,
        })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task The_update_answers_per_provider_what_it_did_and_the_models_appear()
    {
        _endpoints.Lists[ProviderId] = FakeModelEndpointClient.Listed("llama", "broken");
        _endpoints.Results["broken"] = FakeModelEndpointClient.Failed(ModelTestErrorKind.Timeout);

        var response = await _client.PostAsync(SyncPath, null);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        body.EnumerateObject().Select(property => property.Name).ShouldBe(
            ["syncedAt", "providers", "defaultModelName", "switchedOffProvidersWithKey"], ignoreOrder: true);
        body.GetProperty("defaultModelName").GetString().ShouldBe("Name llama");
        var provider = body.GetProperty("providers").EnumerateArray().Single();
        provider.EnumerateObject().Select(property => property.Name).ShouldBe(
            ["providerId", "newModelsCount", "failedModelsCount", "deactivatedModelsCount", "skipped", "listIncomplete"], ignoreOrder: true);
        (provider.GetProperty("providerId").GetString(), provider.GetProperty("newModelsCount").GetInt32(),
                provider.GetProperty("failedModelsCount").GetInt32(), provider.GetProperty("skipped").ValueKind,
                provider.GetProperty("listIncomplete").GetBoolean())
            .ShouldBe((ProviderId, 1, 1, JsonValueKind.Null, false));
        var models = JsonDocument.Parse(await _client.GetStringAsync("/api/llm/models")).RootElement.EnumerateArray()
            .Select(model => (model.GetProperty("modelId").GetString(), model.GetProperty("isEnabled").GetBoolean())).ToList();
        models.ShouldBe([("groq-broken", false), ("groq-llama", true)], ignoreOrder: true);
    }

    [Test]
    public async Task A_skipped_provider_names_the_reason_as_a_string()
    {
        var response = await _client.PostAsync(SyncPath, null);

        var provider = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("providers")[0];
        provider.GetProperty("skipped").GetString().ShouldBe("Unreachable");
    }

    [Test]
    public async Task A_second_update_while_one_runs_is_a_conflict()
    {
        using var running = _factory.Services.GetRequiredService<ILlmModelSyncGate>().TryEnter();

        (await _client.PostAsync(SyncPath, null)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        _endpoints.ListedProviders.ShouldBeEmpty();
    }

    [Test]
    public async Task The_log_lists_the_newest_rows_first_with_names_and_test_results_but_no_provider_text()
    {
        (await _client.PostAsJsonAsync("/api/llm/models", new { modelId = "groq-chosen", modelName = "Chosen", apiModelId = "chosen", providerId = ProviderId }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await _client.PutAsync("/api/llm/models/groq-chosen/default", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        _endpoints.Lists[ProviderId] = FakeModelEndpointClient.Listed("llama", "broken");
        _endpoints.Results["broken"] = FakeModelEndpointClient.Failed(ModelTestErrorKind.RateLimited);
        await _client.PostAsync(SyncPath, null);
        _endpoints.Lists[ProviderId] = FakeModelEndpointClient.Listed("broken", "second");
        await _client.PostAsync(SyncPath, null);

        var entries = JsonDocument.Parse(await _client.GetStringAsync(LogPath)).RootElement.EnumerateArray().ToList();

        entries.Count.ShouldBe(2);
        entries[0].EnumerateObject().Select(property => property.Name).ShouldBe(
            ["id", "providerId", "providerName", "syncedAt", "newModelsCount", "failedModelsCount", "deactivatedModelsCount",
                "newModelNames", "failedModelNames", "deactivatedModelNames", "modelTestResults"], ignoreOrder: true);
        entries[0].GetProperty("newModelNames").EnumerateArray().Select(name => name.GetString()).ShouldBe(["Name second"]);
        entries[0].GetProperty("deactivatedModelNames").EnumerateArray().Select(name => name.GetString()).ShouldBe(["Name llama"]);
        var failed = entries[1].GetProperty("modelTestResults").EnumerateArray()
            .Single(result => result.GetProperty("apiModelId").GetString() == "broken");
        failed.EnumerateObject().Select(property => property.Name).ShouldBe(
            ["apiModelId", "modelName", "passed", "errorKind", "durationMs"], ignoreOrder: true);
        (failed.GetProperty("passed").GetBoolean(), failed.GetProperty("errorKind").GetString()).ShouldBe((false, "RateLimited"));
        (await _client.GetStringAsync($"{LogPath}?limit=1")).ShouldSatisfyAllConditions(
            text => JsonDocument.Parse(text).RootElement.GetArrayLength().ShouldBe(1),
            text => text.ShouldNotContain(ApiKey));
    }

    [Test]
    public async Task A_key_saved_for_a_switched_off_provider_switches_it_on_and_its_own_update_brings_the_models_and_a_default()
    {
        (await _client.PostAsJsonAsync("/api/llm/providers", new
        {
            providerId = OtherProviderId, providerName = "Other", requiresApiKey = true,
            baseUrl = "https://api.other.example/v1/", isEnabled = false, priority = 2,
        })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await _client.PutAsJsonAsync($"/api/llm/providers/{OtherProviderId}", new { apiKey = ApiKey, isEnabled = false }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        _endpoints.Lists[OtherProviderId] = FakeModelEndpointClient.Listed("other-chat");
        _endpoints.Lists[ProviderId] = FakeModelEndpointClient.Listed("llama");

        var response = await _client.PostAsync($"/api/llm/providers/{OtherProviderId}/models/sync", null);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        body.GetProperty("providers").EnumerateArray().Select(provider => provider.GetProperty("providerId").GetString()).ShouldBe([OtherProviderId]);
        body.GetProperty("defaultModelName").GetString().ShouldBe("Name other-chat");
        _endpoints.ListedProviders.ShouldBe([OtherProviderId]);
        var provider = JsonDocument.Parse(await _client.GetStringAsync("/api/llm/providers")).RootElement.EnumerateArray()
            .Single(entry => entry.GetProperty("providerId").GetString() == OtherProviderId);
        provider.GetProperty("isEnabled").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task An_update_of_one_provider_while_one_runs_is_a_conflict()
    {
        using var running = _factory.Services.GetRequiredService<ILlmModelSyncGate>().TryEnter();

        (await _client.PostAsync($"/api/llm/providers/{ProviderId}/models/sync", null)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        _endpoints.ListedProviders.ShouldBeEmpty();
    }

    [TestCase(0)]
    [TestCase(101)]
    public async Task A_limit_outside_one_to_one_hundred_is_refused_with_its_key(int limit)
    {
        var response = await _client.GetAsync($"{LogPath}?limit={limit}");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("errors")
            .EnumerateObject().Select(property => property.Name).ShouldBe(["Limit"]);
    }

    [Test]
    public async Task The_update_needs_the_request_guard_header_and_the_session_and_the_log_needs_the_session()
    {
        using var unguarded = _factory.CreateClient();
        await DistillApiFactory.SignInAsync(unguarded);
        using var anonymous = _factory.CreateGuardedClient();

        (await unguarded.PostAsync(SyncPath, null)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await anonymous.PostAsync(SyncPath, null)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await anonymous.GetAsync(LogPath)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        _endpoints.ListedProviders.ShouldBeEmpty();
    }
}
