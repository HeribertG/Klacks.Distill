// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Reads the list of approved private destinations for the settings.
/// </summary>
/// <param name="repository">The stored entries</param>
/// <param name="deployment">The deployment mode; the list has an effect in the internet mode only</param>
/// <param name="administration">Whether the IT of the company locked the provider settings, and this list with them</param>
public sealed class GetPrivateDestinationsQueryHandler(
    IApprovedPrivateDestinationRepository repository,
    IOptions<DeploymentOptions> deployment,
    IOptions<AdministrationOptions> administration)
    : IRequestHandler<GetPrivateDestinationsQuery, PrivateDestinationsSummary>
{
    public async Task<PrivateDestinationsSummary> Handle(GetPrivateDestinationsQuery request, CancellationToken cancellationToken)
    {
        var entries = await repository.ListAsync(cancellationToken);
        return new PrivateDestinationsSummary(
            deployment.Value.IsInternet,
            administration.Value.ProviderSettingsLocked,
            PrivateDestinationLimits.MaxEntries,
            [.. entries.Select(PrivateDestinationSummaries.Of)]);
    }
}
