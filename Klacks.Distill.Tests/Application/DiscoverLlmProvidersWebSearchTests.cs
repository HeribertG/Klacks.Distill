// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Background;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The provider discovery with the opt-in web search: the plain call never searches, a search adds web candidates (probed like the
/// catalog ones, never taken over), the catalog part is answered in every case, and only one search runs at a time.
/// </summary>
[TestFixture]
public class DiscoverLlmProvidersWebSearchTests
{
    private const int InputTokens = 1000;
    private const int OutputTokens = 200;
    private const int LargeBudget = 10_000_000;
    private const string TwoCandidates =
        "{\"candidates\":[" +
        "{\"name\":\"Example AI\",\"baseUrl\":\"https://api.example.com/v1\",\"docsUrl\":\"https://docs.example.com/start\",\"requiresApiKey\":true}," +
        "{\"name\":\"Groq again\",\"baseUrl\":\"https://api.groq.com/openai/v1/\",\"docsUrl\":\"\",\"requiresApiKey\":true}," +
        "{\"name\":\"Stored again\",\"baseUrl\":\"https://stored.example.net/other\",\"docsUrl\":\"\",\"requiresApiKey\":false}]}";

    private static readonly DateOnly Today = new(2026, 11, 30);

    private ILlmSettingsRepository _settings = null!;
    private IProviderConnectivityProbe _probe = null!;
    private ILlmUsageRepository _usage = null!;
    private FakeProviderWebSearchClient _client = null!;
    private LlmModelSyncGate _gate = null!;
    private List<LlmProviderSetting> _stored = null!;

    [SetUp]
    public void SetUp()
    {
        _stored = [new LlmProviderSetting
        {
            Id = Guid.NewGuid(), ProviderId = LlmProviderIds.DeepSeek, ProviderName = "DeepSeek", BaseUrl = "https://api.deepseek.com/v1/",
            RequiresApiKey = true, ProtectedApiKey = "protected", IsEnabled = true,
        },
        new LlmProviderSetting
        {
            Id = Guid.NewGuid(), ProviderId = "mine", ProviderName = "Mine", BaseUrl = "https://stored.example.net/v1/", RequiresApiKey = false,
        }];
        _settings = Substitute.For<ILlmSettingsRepository>();
        _settings.ListProvidersAsync(Arg.Any<CancellationToken>()).Returns(_ => _stored.ToList());
        _settings.FindDefaultModelAsync(Arg.Any<CancellationToken>()).Returns(new LlmModelSetting
        {
            Id = Guid.NewGuid(), ModelId = "ds", ModelName = "DS", ApiModelId = "deepseek-flash", ProviderId = LlmProviderIds.DeepSeek,
            IsEnabled = true, IsDefault = true,
        });
        _settings.FindProviderAsync(LlmProviderIds.DeepSeek, Arg.Any<CancellationToken>()).Returns(_ => _stored[0]);
        _probe = Substitute.For<IProviderConnectivityProbe>();
        _probe.ProbeAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(ProviderConnectivity.ReachableNeedsKey);
        _usage = Substitute.For<ILlmUsageRepository>();
        _client = new FakeProviderWebSearchClient { Answer = new WebSearchAnswer(WebSearchCallOutcome.Answered, TwoCandidates, InputTokens, OutputTokens, Searched: true) };
        _gate = new LlmModelSyncGate();
    }

    [Test]
    public async Task Without_the_web_search_flag_no_search_runs_and_the_answer_says_not_available_with_no_charge_field()
    {
        var discovery = (await HandleAsync(new DiscoverLlmProvidersQuery())).ShouldNotBeNull();

        discovery.WebSearch.ShouldBe(WebSearchAvailability.NotAvailable);
        discovery.WebSearchTokensCharged.ShouldBeNull();
        _client.Calls.ShouldBeEmpty();
        await _usage.DidNotReceiveWithAnyArgs().GetWebSearchCountAsync(default, default);
        discovery.Candidates.ShouldAllBe(candidate => candidate.Source == ProviderCandidateSource.Catalog);
    }

    [Test]
    public async Task A_search_adds_the_new_web_candidates_after_the_catalog_ones_probed_like_them_and_charged_in_the_answer()
    {
        var discovery = (await HandleAsync(new DiscoverLlmProvidersQuery(WebSearch: true))).ShouldNotBeNull();

        discovery.WebSearch.ShouldBe(WebSearchAvailability.Done);
        discovery.WebSearchTokensCharged.ShouldBe(InputTokens + OutputTokens);
        var web = discovery.Candidates.Where(candidate => candidate.Source == ProviderCandidateSource.Web).ToList();
        web.ShouldBe(
        [
            new LlmProviderCandidate(
                "web-api-example-com", "Example AI", "https://api.example.com/v1/", null, true, "https://docs.example.com/start",
                ProviderCandidateSource.Web, ProviderConnectivity.ReachableNeedsKey),
        ]);
        discovery.Candidates.Take(discovery.Candidates.Count - 1).ShouldAllBe(candidate => candidate.Source == ProviderCandidateSource.Catalog);
        discovery.Candidates.Count(candidate => candidate.Source == ProviderCandidateSource.Catalog)
            .ShouldBe(KnownLlmProviderCatalog.Entries.Count - 1);
        await _probe.Received(1).ProbeAsync("https://api.example.com/v1/", Arg.Any<CancellationToken>());
        await _probe.DidNotReceive().ProbeAsync("https://stored.example.net/other/", Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task A_web_candidate_without_a_docs_page_is_answered_with_a_null_docs_url()
    {
        _client.Answer = new WebSearchAnswer(
            WebSearchCallOutcome.Answered,
            "{\"candidates\":[{\"name\":\"X\",\"baseUrl\":\"https://api.example.com/v1\",\"docsUrl\":\"\",\"requiresApiKey\":true}]}",
            InputTokens, OutputTokens, Searched: true);

        var discovery = (await HandleAsync(new DiscoverLlmProvidersQuery(WebSearch: true))).ShouldNotBeNull();

        discovery.Candidates.Single(candidate => candidate.Source == ProviderCandidateSource.Web).DocsUrl.ShouldBeNull();
    }

    [Test]
    public async Task When_the_search_cannot_run_the_catalog_candidates_are_still_answered_and_the_charge_is_zero()
    {
        _settings.FindDefaultModelAsync(Arg.Any<CancellationToken>()).Returns((LlmModelSetting?)null);

        var discovery = (await HandleAsync(new DiscoverLlmProvidersQuery(WebSearch: true))).ShouldNotBeNull();

        discovery.WebSearch.ShouldBe(WebSearchAvailability.NotConfigured);
        discovery.WebSearchTokensCharged.ShouldBe(0);
        discovery.Candidates.Count.ShouldBe(KnownLlmProviderCatalog.Entries.Count - 1);
        discovery.Candidates.ShouldAllBe(candidate => candidate.Source == ProviderCandidateSource.Catalog);
    }

    [Test]
    public async Task When_the_search_fails_the_catalog_candidates_are_still_answered()
    {
        _client.Answer = new WebSearchAnswer(WebSearchCallOutcome.Refused);

        var discovery = (await HandleAsync(new DiscoverLlmProvidersQuery(WebSearch: true))).ShouldNotBeNull();

        discovery.WebSearch.ShouldBe(WebSearchAvailability.Failed);
        discovery.Candidates.Count.ShouldBe(KnownLlmProviderCatalog.Entries.Count - 1);
    }

    [Test]
    public async Task A_second_search_while_one_runs_gets_no_answer_and_does_nothing()
    {
        using var running = _gate.TryEnter();

        var discovery = await HandleAsync(new DiscoverLlmProvidersQuery(WebSearch: true));

        discovery.ShouldBeNull();
        _client.Calls.ShouldBeEmpty();
        await _probe.DidNotReceiveWithAnyArgs().ProbeAsync(default!, default);
    }

    [Test]
    public async Task The_gate_is_free_again_after_a_search()
    {
        (await HandleAsync(new DiscoverLlmProvidersQuery(WebSearch: true))).ShouldNotBeNull();

        using var lease = _gate.TryEnter();

        lease.ShouldNotBeNull();
    }

    [Test]
    public async Task The_plain_call_does_not_wait_for_or_take_the_gate()
    {
        using var running = _gate.TryEnter();

        (await HandleAsync(new DiscoverLlmProvidersQuery())).ShouldNotBeNull();
    }

    private Task<LlmProviderDiscovery?> HandleAsync(DiscoverLlmProvidersQuery query)
    {
        var clock = Substitute.For<IDistillClock>();
        clock.Today.Returns(Today);
        var distillSettings = Substitute.For<IDistillSettingsProvider>();
        distillSettings.GetAsync(Arg.Any<CancellationToken>()).Returns(new EffectiveDistillSettings("de", LargeBudget, StartGreetingMode.Model));
        var webSearch = new ProviderWebSearch(
            _settings, _client, _usage, clock, distillSettings, new UsageRecordingBreaker(), NullLogger<ProviderWebSearch>.Instance);
        return new DiscoverLlmProvidersQueryHandler(_settings, _probe, new Lazy<ProviderWebSearch>(webSearch), _gate)
            .Handle(query, CancellationToken.None);
    }
}
