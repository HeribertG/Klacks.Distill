// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Tells the security page whether an authenticator is set up, since when, how many recovery codes are left, and whether it may be
/// removed (only in the local mode), and whether replacing it asks for a current code.
/// </summary>
/// <param name="repository">Reads the owner row</param>
/// <param name="factors">Reads the unused recovery codes</param>
/// <param name="deployment">The deployment mode</param>
public sealed class GetSecondFactorStatusQueryHandler(
    IOwnerAccountRepository repository, IOwnerSecondFactorRepository factors, IOptions<DeploymentOptions> deployment)
    : IRequestHandler<GetSecondFactorStatusQuery, SecondFactorStatusResponse>
{
    public async Task<SecondFactorStatusResponse> Handle(GetSecondFactorStatusQuery request, CancellationToken cancellationToken)
    {
        var owner = await repository.FindAsync(cancellationToken);
        if (owner is null || !owner.HasTotp)
        {
            return new SecondFactorStatusResponse(false, null, 0, false, false);
        }

        var left = (await factors.ListUnusedRecoveryCodesAsync(cancellationToken)).Count;
        return new SecondFactorStatusResponse(
            true, owner.TotpEnrolledUtc, left, !deployment.Value.IsInternet, CurrentCodeRule.Applies(owner, request.SessionAuthMethod));
    }
}