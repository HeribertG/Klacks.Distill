// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Keeps only the proposals of a web search that are new: not a provider that is stored, not any entry of the whole catalog (also one
/// the plain discovery would not offer because it is stored), and not the same as an earlier proposal. Two providers are the same
/// when they share the id (without regard to letter case), the endpoint (<see cref="ProviderEndpointComparison.Comparable"/>) or the
/// host. The first of several equal proposals stays.
/// </summary>
internal static class WebCandidateFilter
{
    internal static List<WebProviderProposal> Select(IEnumerable<WebProviderProposal> proposals, IReadOnlyCollection<LlmProviderSetting> stored)
    {
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var urls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var hosts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var provider in stored)
        {
            Remember(ids, urls, hosts, provider.ProviderId, provider.BaseUrl);
        }

        foreach (var entry in KnownLlmProviderCatalog.Entries)
        {
            Remember(ids, urls, hosts, entry.ProviderId, entry.BaseUrl);
        }

        var kept = new List<WebProviderProposal>();
        foreach (var proposal in proposals)
        {
            if (ids.Contains(proposal.ProviderId)
                || urls.Contains(ProviderEndpointComparison.Comparable(proposal.BaseUrl))
                || (ProviderEndpointComparison.HostOf(proposal.BaseUrl) is { } host && hosts.Contains(host)))
            {
                continue;
            }

            Remember(ids, urls, hosts, proposal.ProviderId, proposal.BaseUrl);
            kept.Add(proposal);
        }

        return kept;
    }

    private static void Remember(HashSet<string> ids, HashSet<string> urls, HashSet<string> hosts, string providerId, string? baseUrl)
    {
        ids.Add(providerId);
        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            return;
        }

        urls.Add(ProviderEndpointComparison.Comparable(baseUrl));
        if (ProviderEndpointComparison.HostOf(baseUrl) is { } host)
        {
            hosts.Add(host);
        }
    }
}
