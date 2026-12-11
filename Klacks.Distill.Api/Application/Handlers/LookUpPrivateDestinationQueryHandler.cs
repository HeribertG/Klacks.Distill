// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Reads what the owner typed before an approval. An address or a network is classified as it is; a host name is resolved once and
/// each address is classified, so the owner approves addresses and never a name (whoever controls the name could point it
/// elsewhere later). Nothing is stored and no connection is opened; at most
/// <see cref="PrivateDestinationLimits.MaxResolvedAddresses"/> addresses of a name are answered.
/// </summary>
/// <param name="lookup">Resolves a host name</param>
/// <param name="approvals">Classifies an address or network, the server's own addresses included</param>
/// <param name="deployment">The deployment mode; the look-up exists in the internet mode only</param>
public sealed class LookUpPrivateDestinationQueryHandler(
    IDestinationNameLookup lookup, ApprovedPrivateDestinations approvals, IOptions<DeploymentOptions> deployment)
    : IRequestHandler<LookUpPrivateDestinationQuery, PrivateDestinationLookupResult>
{
    private const int BitsPerByte = 8;

    public async Task<PrivateDestinationLookupResult> Handle(LookUpPrivateDestinationQuery request, CancellationToken cancellationToken)
    {
        if (!deployment.Value.IsInternet)
        {
            return new PrivateDestinationLookupResult(PrivateDestinationLookupOutcome.NotAvailableInLocalMode, []);
        }

        var text = request.Input.Destination?.Trim() ?? string.Empty;
        if (PrivateDestinationRule.TryParse(text, out var entered))
        {
            return Listed([entered]);
        }

        if (text.Length > PrivateDestinationLimits.MaxDestinationLength || Uri.CheckHostName(text) != UriHostNameType.Dns)
        {
            return new PrivateDestinationLookupResult(PrivateDestinationLookupOutcome.DestinationNotValid, []);
        }

        var addresses = await lookup.LookUpAsync(text, cancellationToken);
        return Listed(addresses
            .Select(PrivateDestinationRule.Normalise)
            .Distinct()
            .Take(PrivateDestinationLimits.MaxResolvedAddresses)
            .Select(address => new IPNetwork(address, address.GetAddressBytes().Length * BitsPerByte)));
    }

    private PrivateDestinationLookupResult Listed(IEnumerable<IPNetwork> networks) =>
        new(
            PrivateDestinationLookupOutcome.Listed,
            [.. networks.Select(network => new PrivateDestinationCandidate(PrivateDestinationRule.Display(network), approvals.ClassOf(network)))]);
}
