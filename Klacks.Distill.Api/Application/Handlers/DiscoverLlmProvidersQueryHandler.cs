// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Proposes the catalog providers (<see cref="KnownLlmProviderCatalog"/>) whose id and endpoint are both not stored yet: an id is
/// compared without regard to letter case, an endpoint after trimming, without regard to letter case and with a trailing slash.
/// Every candidate is probed once, all at the same time, without any key. There is no web search; the answer says so.
/// </summary>
/// <param name="repository">Reads the stored providers</param>
/// <param name="probe">Checks whether a catalog endpoint answers</param>
public sealed class DiscoverLlmProvidersQueryHandler(ILlmSettingsRepository repository, IProviderConnectivityProbe probe)
    : IRequestHandler<DiscoverLlmProvidersQuery, LlmProviderDiscovery>
{
    private const string PathSeparator = "/";

    public async Task<LlmProviderDiscovery> Handle(DiscoverLlmProvidersQuery request, CancellationToken cancellationToken)
    {
        var stored = await repository.ListProvidersAsync(cancellationToken);
        var knownIds = stored.Select(provider => provider.ProviderId).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var knownUrls = stored
            .Where(provider => !string.IsNullOrWhiteSpace(provider.BaseUrl))
            .Select(provider => Comparable(provider.BaseUrl!))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var open = KnownLlmProviderCatalog.Entries
            .Where(entry => !knownIds.Contains(entry.ProviderId) && !knownUrls.Contains(Comparable(entry.BaseUrl)))
            .ToList();
        var probes = await Task.WhenAll(open.Select(entry => probe.ProbeAsync(entry.BaseUrl, cancellationToken)));

        var candidates = open
            .Select((entry, index) => new LlmProviderCandidate(
                entry.ProviderId, entry.ProviderName, entry.BaseUrl, entry.ApiVersion, entry.RequiresApiKey, entry.DocsUrl,
                ProviderCandidateSource.Catalog, probes[index]))
            .ToList();
        return new LlmProviderDiscovery(WebSearchAvailability.NotAvailable, candidates);
    }

    private static string Comparable(string baseUrl)
    {
        var trimmed = baseUrl.Trim();
        return trimmed.EndsWith(PathSeparator, StringComparison.Ordinal) ? trimmed : trimmed + PathSeparator;
    }
}
