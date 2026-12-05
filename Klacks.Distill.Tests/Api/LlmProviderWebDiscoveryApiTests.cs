// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Net.Mime;
using System.Text;
using System.Text.Json;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Tests.Application;
using Klacks.Distill.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The provider discovery with the opt-in web search through the API: the plain call stays as it was, a search reports what became of
/// it, its web candidates carry the web source, and the day's cap, the usage row and the one-at-a-time rule hold. The provider's search
/// and the probes are fakes; nothing leaves the process.
/// </summary>
[TestFixture]
public class LlmProviderWebDiscoveryApiTests
{
    private const string DiscoverPath = "/api/llm/providers/discover";
    private const string ProvidersPath = "/api/llm/providers";
    private const string ModelsPath = "/api/llm/models";
    private const string ModelId = "deepseek-flash-model";
    private const int InputTokens = 4000;
    private const int OutputTokens = 300;
    private const string Answer =
        "{\"candidates\":[{\"name\":\"Example AI\",\"baseUrl\":\"https://api.example.com/v1\",\"docsUrl\":\"https://docs.example.com/start\",\"requiresApiKey\":true}]}";

    private FakeProviderWebSearchClient _search = null!;
    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _search = new FakeProviderWebSearchClient();
        _factory = new DistillApiFactory(services =>
        {
            services.RemoveAll<IProviderWebSearchClient>();
            services.AddSingleton<IProviderWebSearchClient>(_search);
            services.RemoveAll<IProviderConnectivityProbe>();
            var probe = Substitute.For<IProviderConnectivityProbe>();
            probe.ProbeAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(ProviderConnectivity.ReachableNeedsKey);
            services.AddSingleton(probe);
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
        _search.Calls.Clear();
        _search.Answer = new WebSearchAnswer(WebSearchCallOutcome.Answered, Answer, InputTokens, OutputTokens, Searched: true);
    }

    [TestCase(null)]
    [TestCase("{}")]
    [TestCase("{\"webSearch\":false}")]
    public async Task A_call_without_a_body_or_without_the_flag_is_the_plain_catalog_discovery_and_never_searches(string? body)
    {
        var response = await PostAsync(body);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var discovery = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        discovery.EnumerateObject().Select(property => property.Name).ShouldBe(["webSearch", "candidates"], ignoreOrder: true);
        discovery.GetProperty("webSearch").GetString().ShouldBe("NotAvailable");
        discovery.GetProperty("candidates").GetArrayLength().ShouldBe(KnownLlmProviderCatalog.Entries.Count);
        _search.Calls.ShouldBeEmpty();
    }

    [Test]
    public async Task A_search_without_a_default_model_is_not_configured_with_zero_tokens_and_still_lists_the_catalog()
    {
        var response = await PostAsync("{\"webSearch\":true}");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var discovery = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        discovery.EnumerateObject().Select(property => property.Name).ShouldBe(
            ["webSearch", "candidates", "webSearchTokensCharged"], ignoreOrder: true);
        discovery.GetProperty("webSearch").GetString().ShouldBe("NotConfigured");
        discovery.GetProperty("webSearchTokensCharged").GetInt32().ShouldBe(0);
        discovery.GetProperty("candidates").GetArrayLength().ShouldBe(KnownLlmProviderCatalog.Entries.Count);
        _search.Calls.ShouldBeEmpty();
    }

    [Test]
    public async Task A_search_by_a_deepseek_default_model_adds_the_web_candidate_and_writes_its_tokens_and_one_search_to_the_day()
    {
        await UseDeepSeekAsDefaultAsync();

        var response = await PostAsync("{\"webSearch\":true}");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var discovery = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        discovery.GetProperty("webSearch").GetString().ShouldBe("Done");
        discovery.GetProperty("webSearchTokensCharged").GetInt32().ShouldBe(InputTokens + OutputTokens);
        var candidates = discovery.GetProperty("candidates").EnumerateArray().ToList();
        candidates.Count(candidate => candidate.GetProperty("source").GetString() == "Catalog").ShouldBe(KnownLlmProviderCatalog.Entries.Count - 1);
        var web = candidates.Single(candidate => candidate.GetProperty("source").GetString() == "Web");
        web.EnumerateObject().Select(property => property.Name).ShouldBe(
            ["providerId", "providerName", "baseUrl", "apiVersion", "requiresApiKey", "docsUrl", "source", "connectivity"], ignoreOrder: true);
        (web.GetProperty("providerId").GetString(), web.GetProperty("providerName").GetString(), web.GetProperty("baseUrl").GetString(),
                web.GetProperty("apiVersion").ValueKind, web.GetProperty("requiresApiKey").GetBoolean(), web.GetProperty("docsUrl").GetString(),
                web.GetProperty("connectivity").GetString())
            .ShouldBe(("web-api-example-com", "Example AI", "https://api.example.com/v1/", JsonValueKind.Null, true, "https://docs.example.com/start", "ReachableNeedsKey"));
        _search.Calls.ShouldBe([(LlmProviderIds.DeepSeek, "deepseek-flash")]);
        (await UsageOfTodayAsync()).ShouldBe((InputTokens, OutputTokens, 1));
        await using var context = TestDatabase.CreateContext();
        (await context.LlmProviderSettings.CountAsync(provider => provider.ProviderId == "web-api-example-com")).ShouldBe(0);
    }

    [Test]
    public async Task The_fourth_search_of_the_day_is_skipped_for_the_budget_without_a_call()
    {
        await UseDeepSeekAsDefaultAsync();
        for (var search = 0; search < WebSearchLimits.MaxPerDay; search++)
        {
            await PostAsync("{\"webSearch\":true}");
        }

        var response = await PostAsync("{\"webSearch\":true}");

        var discovery = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        discovery.GetProperty("webSearch").GetString().ShouldBe("SkippedBudget");
        discovery.GetProperty("webSearchTokensCharged").GetInt32().ShouldBe(0);
        _search.Calls.Count.ShouldBe(WebSearchLimits.MaxPerDay);
        (await UsageOfTodayAsync()).WebSearches.ShouldBe(WebSearchLimits.MaxPerDay);
    }

    [Test]
    public async Task A_search_while_another_one_runs_is_a_conflict_and_the_plain_call_still_works()
    {
        await UseDeepSeekAsDefaultAsync();
        using var running = _factory.Services.GetRequiredService<ILlmModelSyncGate>().TryEnter();

        (await PostAsync("{\"webSearch\":true}")).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await PostAsync(null)).StatusCode.ShouldBe(HttpStatusCode.OK);
        _search.Calls.ShouldBeEmpty();
    }

    [TestCase("{")]
    [TestCase("{\"webSearch\":\"yes\"}")]
    [TestCase("[]")]
    public async Task A_body_that_is_not_the_input_shape_is_refused_before_anything_runs(string body)
    {
        await UseDeepSeekAsDefaultAsync();

        (await PostAsync(body)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        _search.Calls.ShouldBeEmpty();
    }

    [Test]
    public async Task The_search_needs_the_request_guard_header_and_the_session()
    {
        using var unguarded = _factory.CreateClient();
        await DistillApiFactory.SignInAsync(unguarded);
        using var anonymous = _factory.CreateGuardedClient();
        using var content = new StringContent("{\"webSearch\":true}", Encoding.UTF8, MediaTypeNames.Application.Json);

        (await unguarded.PostAsync(DiscoverPath, content)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await anonymous.PostAsync(DiscoverPath, new StringContent("{\"webSearch\":true}", Encoding.UTF8, MediaTypeNames.Application.Json)))
            .StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        _search.Calls.ShouldBeEmpty();
    }

    private async Task UseDeepSeekAsDefaultAsync()
    {
        (await _client.PostAsJsonAsync(ProvidersPath, new
        {
            providerId = LlmProviderIds.DeepSeek, providerName = "DeepSeek", apiKey = "sk-deepseek-web-discovery-test-1", requiresApiKey = true,
            baseUrl = "https://api.deepseek.com/v1/", apiVersion = "v1", isEnabled = true, priority = 1,
        })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await _client.PostAsJsonAsync(ModelsPath, new { modelId = ModelId, modelName = "Flash", apiModelId = "deepseek-flash", providerId = LlmProviderIds.DeepSeek }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await _client.PutAsync($"{ModelsPath}/{ModelId}/default", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    private Task<HttpResponseMessage> PostAsync(string? body) =>
        body is null
            ? _client.PostAsync(DiscoverPath, null)
            : _client.PostAsync(DiscoverPath, new StringContent(body, Encoding.UTF8, MediaTypeNames.Application.Json));

    private async Task<(int InputTokens, int OutputTokens, int WebSearches)> UsageOfTodayAsync()
    {
        var today = _factory.Services.GetRequiredService<IDistillClock>().Today;
        await using var context = TestDatabase.CreateContext();
        var row = await context.LlmUsageDays.AsNoTracking().SingleAsync(usage => usage.Day == today);
        return (row.InputTokens, row.OutputTokens, row.WebSearches);
    }
}
