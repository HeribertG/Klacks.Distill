// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Proposes the catalog providers (<see cref="KnownLlmProviderCatalog"/>) whose id and endpoint are both not stored yet: an id is
/// compared without regard to letter case, an endpoint after trimming, without regard to letter case and with a trailing slash.
/// Every candidate is probed once, all at the same time, without any key. Without the web search flag nothing else happens and the
/// answer says the web search is not available. With it, one web search runs first (<see cref="ProviderWebSearch"/>) while no other
/// search or model update runs (<see cref="ILlmModelSyncGate"/>; null when one does), and its proposals that are not known yet
/// (<see cref="WebCandidateFilter"/>) follow the catalog candidates, probed like them; the catalog candidates are answered whatever
/// became of the search, which is reported in the answer together with the tokens it charged. A web candidate is never stored.
/// </summary>
/// <param name="repository">Reads the stored providers</param>
/// <param name="probe">Checks whether an endpoint answers</param>
/// <param name="webSearch">Runs the one web search; created only when a search is asked for, because creating it reads the
/// installation clock, which fails for an invalid time zone, and the plain call must keep working then</param>
/// <param name="gate">Lets one web search or model update run at a time</param>
public sealed class DiscoverLlmProvidersQueryHandler(
    ILlmSettingsRepository repository, IProviderConnectivityProbe probe, Lazy<ProviderWebSearch> webSearch, ILlmModelSyncGate gate)
    : IRequestHandler<DiscoverLlmProvidersQuery, LlmProviderDiscovery?>
{
    public async Task<LlmProviderDiscovery?> Handle(DiscoverLlmProvidersQuery request, CancellationToken cancellationToken)
    {
        using var lease = request.WebSearch ? gate.TryEnter() : null;
        if (request.WebSearch && lease is null)
        {
            return null;
        }

        var stored = await repository.ListProvidersAsync(cancellationToken);
        var knownIds = stored.Select(provider => provider.ProviderId).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var knownUrls = stored
            .Where(provider => !string.IsNullOrWhiteSpace(provider.BaseUrl))
            .Select(provider => ProviderEndpointComparison.Comparable(provider.BaseUrl!))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var open = KnownLlmProviderCatalog.Entries
            .Where(entry => !knownIds.Contains(entry.ProviderId) && !knownUrls.Contains(ProviderEndpointComparison.Comparable(entry.BaseUrl)))
            .ToList();
        var run = request.WebSearch ? await webSearch.Value.RunAsync(cancellationToken) : null;
        var web = run is null ? [] : WebCandidateFilter.Select(run.Proposals, stored);
        var probes = await Task.WhenAll(
            open.Select(entry => entry.BaseUrl).Concat(web.Select(proposal => proposal.BaseUrl)).Select(url => probe.ProbeAsync(url, cancellationToken)));

        var candidates = open
            .Select((entry, index) => new LlmProviderCandidate(
                entry.ProviderId, entry.ProviderName, entry.BaseUrl, entry.ApiVersion, entry.RequiresApiKey, entry.DocsUrl,
                ProviderCandidateSource.Catalog, probes[index]))
            .Concat(web.Select((proposal, index) => new LlmProviderCandidate(
                proposal.ProviderId, proposal.ProviderName, proposal.BaseUrl, null, proposal.RequiresApiKey, proposal.DocsUrl,
                ProviderCandidateSource.Web, probes[open.Count + index])))
            .ToList();
        return new LlmProviderDiscovery(run?.Outcome ?? WebSearchAvailability.NotAvailable, candidates, run?.TokensCharged);
    }
}
