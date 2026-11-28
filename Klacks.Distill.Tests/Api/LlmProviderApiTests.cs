// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// Creating, changing and deleting a provider through the API: statuses, the problem-details keys of a refusal, and what stays.
/// </summary>
[TestFixture]
public class LlmProviderApiTests
{
    private const string ProvidersPath = "/api/llm/providers";
    private const string ModelsPath = "/api/llm/models";
    private const string ProviderId = "groq";
    private const string ApiKey = "gsk-provider-api-test-key-91ab";
    private const string ErrorsProperty = "errors";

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
    public async Task A_created_provider_is_listed_with_its_normalised_endpoint_version_and_priority_and_never_its_key()
    {
        var response = await _client.PostAsJsonAsync(ProvidersPath, NewProvider());

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var body = await _client.GetStringAsync(ProvidersPath);
        body.ShouldNotContain(ApiKey);
        var provider = Provider(body, ProviderId);
        provider.GetProperty("providerName").GetString().ShouldBe("Groq");
        provider.GetProperty("baseUrl").GetString().ShouldBe("https://api.groq.com/openai/v1/");
        provider.GetProperty("apiVersion").GetString().ShouldBe("v1");
        provider.GetProperty("priority").GetInt32().ShouldBe(7);
        provider.GetProperty("hasApiKey").GetBoolean().ShouldBeTrue();
        provider.GetProperty("requiresApiKey").GetBoolean().ShouldBeTrue();
        provider.GetProperty("isEnabled").GetBoolean().ShouldBeTrue();
        string.Join("\n", _factory.Logs.AllText).ShouldNotContain(ApiKey);
    }

    [Test]
    public async Task The_list_is_ordered_by_priority_lowest_number_first_then_by_id()
    {
        await _client.PostAsJsonAsync(ProvidersPath, NewProvider(providerId: "b-late", priority: 9));
        await _client.PostAsJsonAsync(ProvidersPath, NewProvider(providerId: "c-early", priority: 2));
        await _client.PostAsJsonAsync(ProvidersPath, NewProvider(providerId: "a-late", priority: 9));

        var ids = JsonDocument.Parse(await _client.GetStringAsync(ProvidersPath)).RootElement.EnumerateArray()
            .Select(provider => provider.GetProperty("providerId").GetString()).ToList();

        ids.ShouldBe(["c-early", "a-late", "b-late"]);
    }

    [TestCase(ProviderId)]
    [TestCase("GroQ")]
    public async Task An_id_that_exists_in_any_letter_case_is_a_conflict(string secondId)
    {
        await _client.PostAsJsonAsync(ProvidersPath, NewProvider());

        var response = await _client.PostAsJsonAsync(ProvidersPath, NewProvider(providerId: secondId));

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [TestCase("bad/id", "ProviderId")]
    [TestCase("a b", "ProviderId")]
    [TestCase("", "ProviderId")]
    [TestCase("x23456789012345678901234567890123456789012345678901", "ProviderId")]
    public async Task A_bad_id_is_refused_with_its_key(string providerId, string key)
    {
        var response = await _client.PostAsJsonAsync(ProvidersPath, NewProvider(providerId: providerId));

        await ShouldBeRefusedWithAsync(response, key);
    }

    [Test]
    public async Task A_key_longer_than_the_limit_is_refused_with_its_key_and_never_echoed()
    {
        var tooLong = new string('k', 801);

        var response = await _client.PostAsJsonAsync(ProvidersPath, NewProvider(apiKey: tooLong));

        await ShouldBeRefusedWithAsync(response, "ApiKey");
        (await response.Content.ReadAsStringAsync()).ShouldNotContain(tooLong[..20]);
    }

    [TestCase("http://llm.example.org/v1/")]
    [TestCase("https://user:pass@llm.example.org/v1/")]
    [TestCase("https://llm.example.org/v1/#part")]
    [TestCase("ftp://llm.example.org/v1/")]
    public async Task An_endpoint_that_is_not_allowed_is_refused_with_the_base_url_key(string baseUrl)
    {
        var response = await _client.PostAsJsonAsync(ProvidersPath, NewProvider(baseUrl: baseUrl));

        await ShouldBeRefusedWithAsync(response, "BaseUrl");
        await ShouldHaveNoProviderAsync();
    }

    [TestCase("", "ProviderName")]
    [TestCase("\u202E\u200B", "ProviderName")]
    public async Task A_name_that_is_empty_or_empty_after_cleaning_is_refused_with_its_key(string name, string key)
    {
        var response = await _client.PostAsJsonAsync(ProvidersPath, NewProvider(providerName: name));

        await ShouldBeRefusedWithAsync(response, key);
        await ShouldHaveNoProviderAsync();
    }

    [TestCase(0)]
    [TestCase(101)]
    public async Task A_priority_outside_one_to_one_hundred_is_refused_with_its_key(int priority)
    {
        var response = await _client.PostAsJsonAsync(ProvidersPath, NewProvider(priority: priority));

        await ShouldBeRefusedWithAsync(response, "Priority");
    }

    [Test]
    public async Task An_api_version_with_characters_a_header_cannot_carry_is_refused_with_its_key()
    {
        var response = await _client.PostAsJsonAsync(ProvidersPath, NewProvider(apiVersion: "v1\r\nX: y"));

        await ShouldBeRefusedWithAsync(response, "ApiVersion");
    }

    [Test]
    public async Task Creating_needs_the_request_guard_header_and_the_session()
    {
        using var unguarded = _factory.CreateClient();
        await DistillApiFactory.SignInAsync(unguarded);
        using var anonymous = _factory.CreateGuardedClient();

        (await unguarded.PostAsJsonAsync(ProvidersPath, NewProvider())).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await anonymous.PostAsJsonAsync(ProvidersPath, NewProvider())).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        await ShouldHaveNoProviderAsync();
    }

    [Test]
    public async Task Changing_name_key_requirement_version_and_priority_is_stored()
    {
        await _client.PostAsJsonAsync(ProvidersPath, NewProvider());

        var response = await _client.PutAsJsonAsync(
            $"{ProvidersPath}/{ProviderId}",
            new { providerName = "Groq Cloud", requiresApiKey = false, apiVersion = "v2", priority = 3, isEnabled = false });

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var provider = Provider(await _client.GetStringAsync(ProvidersPath), ProviderId);
        provider.GetProperty("providerName").GetString().ShouldBe("Groq Cloud");
        provider.GetProperty("requiresApiKey").GetBoolean().ShouldBeFalse();
        provider.GetProperty("apiVersion").GetString().ShouldBe("v2");
        provider.GetProperty("priority").GetInt32().ShouldBe(3);
        provider.GetProperty("isEnabled").GetBoolean().ShouldBeFalse();
        provider.GetProperty("hasApiKey").GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task A_change_without_the_new_fields_keeps_them()
    {
        await _client.PostAsJsonAsync(ProvidersPath, NewProvider());

        var response = await _client.PutAsJsonAsync($"{ProvidersPath}/{ProviderId}", new { isEnabled = true });

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var provider = Provider(await _client.GetStringAsync(ProvidersPath), ProviderId);
        provider.GetProperty("providerName").GetString().ShouldBe("Groq");
        provider.GetProperty("requiresApiKey").GetBoolean().ShouldBeTrue();
        provider.GetProperty("apiVersion").GetString().ShouldBe("v1");
        provider.GetProperty("priority").GetInt32().ShouldBe(7);
    }

    [TestCase("{\"isEnabled\":true,\"priority\":0}", "Priority")]
    [TestCase("{\"isEnabled\":true,\"providerName\":\"\\u202E\"}", "ProviderName")]
    [TestCase("{\"isEnabled\":true,\"apiVersion\":\"a b\"}", "ApiVersion")]
    public async Task A_change_that_breaks_a_rule_is_refused_with_its_key_and_changes_nothing(string json, string key)
    {
        await _client.PostAsJsonAsync(ProvidersPath, NewProvider());

        var response = await _client.PutAsync(
            $"{ProvidersPath}/{ProviderId}", new StringContent(json, System.Text.Encoding.UTF8, "application/json"));

        await ShouldBeRefusedWithAsync(response, key);
        var provider = Provider(await _client.GetStringAsync(ProvidersPath), ProviderId);
        (provider.GetProperty("providerName").GetString(), provider.GetProperty("priority").GetInt32()).ShouldBe(("Groq", 7));
    }

    [Test]
    public async Task Deleting_removes_the_provider_and_its_models_and_keeps_todays_usage()
    {
        await _client.PostAsJsonAsync(ProvidersPath, NewProvider());
        await _client.PostAsJsonAsync(ModelsPath, new { modelId = "groq-llama", modelName = "Llama", apiModelId = "llama", providerId = ProviderId });
        await using (var context = TestDatabase.CreateContext())
        {
            context.LlmUsageDays.Add(new LlmUsageDay { Day = new DateOnly(2026, 11, 29), InputTokens = 40, OutputTokens = 2 });
            await context.SaveChangesAsync();
        }

        var response = await _client.DeleteAsync($"{ProvidersPath}/{ProviderId}");

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await ShouldHaveNoProviderAsync();
        await using var check = TestDatabase.CreateContext();
        (await check.LlmModelSettings.CountAsync()).ShouldBe(0);
        (await check.LlmProviderSettings.CountAsync(provider => provider.ProtectedApiKey != null)).ShouldBe(0);
        (await check.LlmUsageDays.SingleAsync()).InputTokens.ShouldBe(40);
    }

    [Test]
    public async Task Deleting_an_unknown_provider_is_not_found()
    {
        (await _client.DeleteAsync($"{ProvidersPath}/{ProviderId}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Deleting_the_provider_of_the_default_model_is_a_conflict_and_keeps_everything()
    {
        await _client.PostAsJsonAsync(ProvidersPath, NewProvider());
        await _client.PostAsJsonAsync(ModelsPath, new { modelId = "groq-llama", modelName = "Llama", apiModelId = "llama", providerId = ProviderId });
        await _client.PostAsJsonAsync(ModelsPath, new { modelId = "groq-other", modelName = "Other", apiModelId = "other", providerId = ProviderId });
        (await _client.PutAsync($"{ModelsPath}/groq-llama/default", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var response = await _client.DeleteAsync($"{ProvidersPath}/{ProviderId}");

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        Provider(await _client.GetStringAsync(ProvidersPath), ProviderId).GetProperty("providerId").GetString().ShouldBe(ProviderId);
        await using var check = TestDatabase.CreateContext();
        (await check.LlmModelSettings.CountAsync()).ShouldBe(2);
    }

    [Test]
    public async Task Deleting_needs_the_request_guard_header()
    {
        await _client.PostAsJsonAsync(ProvidersPath, NewProvider());
        using var unguarded = _factory.CreateClient();
        await DistillApiFactory.SignInAsync(unguarded);

        (await unguarded.DeleteAsync($"{ProvidersPath}/{ProviderId}")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task Discovery_offers_the_catalog_providers_not_stored_yet_with_their_probe_result_and_no_web_search()
    {
        await _client.PostAsJsonAsync(ProvidersPath, NewProvider());

        var response = await _client.PostAsync($"{ProvidersPath}/discover", null);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var discovery = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        discovery.EnumerateObject().Select(property => property.Name).ShouldBe(["webSearch", "candidates"], ignoreOrder: true);
        discovery.GetProperty("webSearch").GetString().ShouldBe("NotAvailable");
        var candidates = discovery.GetProperty("candidates").EnumerateArray().ToList();
        candidates.Select(candidate => candidate.GetProperty("providerId").GetString()).ShouldNotContain(ProviderId);
        candidates.Count.ShouldBe(Klacks.Distill.Api.Application.Constants.KnownLlmProviderCatalog.Entries.Count - 1);
        candidates[0].EnumerateObject().Select(property => property.Name).ShouldBe(
            ["providerId", "providerName", "baseUrl", "apiVersion", "requiresApiKey", "docsUrl", "source", "connectivity"], ignoreOrder: true);
        candidates.ShouldAllBe(candidate =>
            candidate.GetProperty("source").GetString() == "Catalog" && candidate.GetProperty("connectivity").GetString() == "Unreachable");
    }

    [Test]
    public async Task Discovery_needs_the_request_guard_header_and_the_session()
    {
        using var unguarded = _factory.CreateClient();
        await DistillApiFactory.SignInAsync(unguarded);
        using var anonymous = _factory.CreateGuardedClient();

        (await unguarded.PostAsync($"{ProvidersPath}/discover", null)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await anonymous.PostAsync($"{ProvidersPath}/discover", null)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    private static object NewProvider(
        string providerId = ProviderId, string providerName = "Groq", string? apiKey = ApiKey,
        string baseUrl = "https://api.groq.com/openai/v1", string apiVersion = "v1", int priority = 7) => new
    {
        providerId, providerName, apiKey, requiresApiKey = true, baseUrl, apiVersion, isEnabled = true, priority,
    };

    private static JsonElement Provider(string body, string providerId) =>
        JsonDocument.Parse(body).RootElement.EnumerateArray().Single(provider => provider.GetProperty("providerId").GetString() == providerId);

    private static async Task ShouldBeRefusedWithAsync(HttpResponseMessage response, string key)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var errors = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty(ErrorsProperty);
        errors.EnumerateObject().Select(property => property.Name).ShouldContain(key);
    }

    private static async Task ShouldHaveNoProviderAsync()
    {
        await using var check = TestDatabase.CreateContext();
        (await check.LlmProviderSettings.CountAsync(provider => provider.ProviderId == ProviderId)).ShouldBe(0);
    }
}
