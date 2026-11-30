// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Models;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// Which proposals of a web search are new: not the same provider as a stored one, as any catalog entry, or as an earlier proposal,
/// by id, by endpoint or by host.
/// </summary>
[TestFixture]
public class WebCandidateFilterTests
{
    [Test]
    public void A_new_proposal_is_kept_in_order()
    {
        var kept = WebCandidateFilter.Select([Proposal("web-a-one-com", "https://a.one.com/v1/"), Proposal("web-b-two-com", "https://b.two.com/v1/")], []);

        kept.Select(proposal => proposal.ProviderId).ShouldBe(["web-a-one-com", "web-b-two-com"]);
    }

    [Test]
    public void A_proposal_is_dropped_when_a_stored_provider_has_its_id_endpoint_or_host()
    {
        var stored = new List<LlmProviderSetting>
        {
            Stored("WEB-SAME-ID", "https://other.example.org/v1/"),
            Stored("mine", "  HTTPS://Same.Url.com/v1  "),
            Stored("mine-two", "https://same-host.com/old/path/"),
        };

        var kept = WebCandidateFilter.Select(
            [
                Proposal("web-same-id", "https://x.one.com/v1/"),
                Proposal("web-same-url-com", "https://same.url.com/v1/"),
                Proposal("web-same-host-com", "https://same-host.com/v2/"),
                Proposal("web-fresh-com", "https://fresh.com/v1/"),
            ],
            stored);

        kept.Select(proposal => proposal.ProviderId).ShouldBe(["web-fresh-com"]);
    }

    [Test]
    public void A_proposal_is_dropped_when_it_is_any_catalog_entry_also_one_that_is_stored_or_would_not_be_offered_anyway()
    {
        var kept = WebCandidateFilter.Select(
            [
                Proposal("web-api-groq-com", "https://api.groq.com/openai/v1/"),
                Proposal("web-openrouter-ai", "https://openrouter.ai/other/"),
                Proposal("groq", "https://x.example.net/v1/"),
                Proposal("web-fresh-net", "https://fresh.example.net/v1/"),
            ],
            []);

        kept.Select(proposal => proposal.ProviderId).ShouldBe(["web-fresh-net"]);
    }

    [Test]
    public void Within_the_result_the_first_of_two_proposals_with_the_same_id_endpoint_or_host_wins()
    {
        var kept = WebCandidateFilter.Select(
            [
                Proposal("web-a-one-com", "https://a.one.com/v1/"),
                Proposal("web-a-one-com", "https://a.one.com/v1/"),
                Proposal("web-a-one-com-2", "https://A.ONE.com/v1"),
                Proposal("web-other-id", "https://a.one.com/v2/"),
                Proposal("web-b-two-com", "https://b.two.com/v1/"),
            ],
            []);

        kept.Select(proposal => proposal.ProviderId).ShouldBe(["web-a-one-com", "web-b-two-com"]);
    }

    private static WebProviderProposal Proposal(string providerId, string baseUrl) => new(providerId, providerId, baseUrl, null, true);

    private static LlmProviderSetting Stored(string providerId, string baseUrl) => new()
    {
        Id = Guid.NewGuid(), ProviderId = providerId, ProviderName = providerId, BaseUrl = baseUrl, RequiresApiKey = true,
    };
}
