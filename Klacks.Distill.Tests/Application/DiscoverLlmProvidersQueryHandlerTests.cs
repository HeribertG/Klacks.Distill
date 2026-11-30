// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Background;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class DiscoverLlmProvidersQueryHandlerTests
{
    private ILlmSettingsRepository _repository = null!;
    private IProviderConnectivityProbe _probe = null!;
    private DiscoverLlmProvidersQueryHandler _handler = null!;
    private List<LlmProviderSetting> _stored = null!;

    [SetUp]
    public void SetUp()
    {
        _stored = [];
        _repository = Substitute.For<ILlmSettingsRepository>();
        _repository.ListProvidersAsync(Arg.Any<CancellationToken>()).Returns(_ => _stored.ToList());
        _probe = Substitute.For<IProviderConnectivityProbe>();
        _probe.ProbeAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(ProviderConnectivity.Reachable);
        var webSearch = new ProviderWebSearch(
            _repository, new FakeProviderWebSearchClient(), Substitute.For<ILlmUsageRepository>(), Substitute.For<IDistillClock>(),
            Substitute.For<IDistillSettingsProvider>(), new UsageRecordingBreaker(), NullLogger<ProviderWebSearch>.Instance);
        _handler = new DiscoverLlmProvidersQueryHandler(_repository, _probe, new Lazy<ProviderWebSearch>(webSearch), new LlmModelSyncGate());
    }

    [Test]
    public async Task Without_stored_providers_every_catalog_entry_is_a_candidate_probed_once_with_web_search_not_available()
    {
        var discovery = (await _handler.Handle(new DiscoverLlmProvidersQuery(), CancellationToken.None)).ShouldNotBeNull();

        discovery.WebSearch.ShouldBe(WebSearchAvailability.NotAvailable);
        discovery.Candidates.Select(candidate => candidate.ProviderId)
            .ShouldBe(KnownLlmProviderCatalog.Entries.Select(entry => entry.ProviderId));
        discovery.Candidates.ShouldAllBe(candidate =>
            candidate.Source == ProviderCandidateSource.Catalog && candidate.Connectivity == ProviderConnectivity.Reachable);
        foreach (var entry in KnownLlmProviderCatalog.Entries)
        {
            await _probe.Received(1).ProbeAsync(entry.BaseUrl, Arg.Any<CancellationToken>());
        }
    }

    [Test]
    public async Task An_entry_whose_id_or_base_url_is_known_in_any_letter_case_or_without_slash_is_left_out_and_not_probed()
    {
        _stored.Add(Stored("GROQ", "https://example.org/other/"));
        _stored.Add(Stored("my-router", "  HTTPS://OPENROUTER.AI/api/v1 "));

        var discovery = (await _handler.Handle(new DiscoverLlmProvidersQuery(), CancellationToken.None)).ShouldNotBeNull();

        var ids = discovery.Candidates.Select(candidate => candidate.ProviderId).ToList();
        ids.ShouldNotContain("groq");
        ids.ShouldNotContain("openrouter");
        await _probe.DidNotReceive().ProbeAsync("https://api.groq.com/openai/v1/", Arg.Any<CancellationToken>());
        await _probe.DidNotReceive().ProbeAsync("https://openrouter.ai/api/v1/", Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task A_candidate_carries_the_catalog_data_and_its_own_probe_result()
    {
        _probe.ProbeAsync("https://api.groq.com/openai/v1/", Arg.Any<CancellationToken>()).Returns(ProviderConnectivity.ReachableNeedsKey);

        var discovery = (await _handler.Handle(new DiscoverLlmProvidersQuery(), CancellationToken.None)).ShouldNotBeNull();

        var groq = discovery.Candidates.Single(candidate => candidate.ProviderId == "groq");
        (groq.ProviderName, groq.BaseUrl, groq.RequiresApiKey, groq.DocsUrl, groq.Connectivity).ShouldBe(
            ("Groq", "https://api.groq.com/openai/v1/", true, "https://console.groq.com/docs/openai", ProviderConnectivity.ReachableNeedsKey));
    }

    [Test]
    public void Every_catalog_entry_passes_the_endpoint_rule_and_the_id_pattern()
    {
        foreach (var entry in KnownLlmProviderCatalog.Entries)
        {
            Klacks.Distill.Api.Application.Services.ProviderBaseUrlRule.Normalize(entry.BaseUrl, entry.RequiresApiKey, entry.RequiresApiKey)
                .ShouldBe(entry.BaseUrl, entry.ProviderId);
            System.Text.RegularExpressions.Regex.IsMatch(entry.ProviderId, LlmProviderRules.IdPattern).ShouldBeTrue(entry.ProviderId);
        }
    }

    [Test]
    public void The_catalog_entries_of_the_preset_ids_use_the_preset_endpoint_and_version_the_provider_clients_expect()
    {
        var anthropic = KnownLlmProviderCatalog.Entries.Single(entry => entry.ProviderId == LlmProviderIds.Anthropic);
        var google = KnownLlmProviderCatalog.Entries.Single(entry => entry.ProviderId == LlmProviderIds.Google);

        anthropic.ApiVersion.ShouldBe("2023-06-01");
        google.BaseUrl.ShouldBe("https://generativelanguage.googleapis.com/v1/");
    }

    private static LlmProviderSetting Stored(string providerId, string baseUrl) => new()
    {
        Id = Guid.NewGuid(), ProviderId = providerId, ProviderName = providerId, BaseUrl = baseUrl, RequiresApiKey = true,
    };
}
