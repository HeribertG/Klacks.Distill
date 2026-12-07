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
/// Tells the security page whether an authenticator is set up, since when, how many recovery codes are left (also without an
/// authenticator in the internet mode, where the owner may have chosen a passkey at the setup), and whether it may be
/// removed (only in the local mode), whether replacing it asks for a current code, and how many passkeys exist.
/// </summary>
/// <param name="repository">Reads the owner row</param>
/// <param name="factors">Reads the unused recovery codes</param>
/// <param name="deployment">The deployment mode</param>
/// <param name="passkeys">Reads the passkeys</param>
public sealed class GetSecondFactorStatusQueryHandler(
    IOwnerAccountRepository repository,
    IOwnerSecondFactorRepository factors,
    IOptions<DeploymentOptions> deployment,
    IOwnerPasskeyRepository passkeys)
    : IRequestHandler<GetSecondFactorStatusQuery, SecondFactorStatusResponse>
{
    public async Task<SecondFactorStatusResponse> Handle(GetSecondFactorStatusQuery request, CancellationToken cancellationToken)
    {
        var owner = await repository.FindAsync(cancellationToken);
        var passkeyCount = owner is null ? 0 : (await passkeys.ListAsync(cancellationToken)).Count;
        if (owner is null || (!owner.HasTotp && !deployment.Value.IsInternet))
        {
            return new SecondFactorStatusResponse(false, null, 0, false, false, passkeyCount);
        }

        var left = (await factors.ListUnusedRecoveryCodesAsync(cancellationToken)).Count;
        return new SecondFactorStatusResponse(
            owner.HasTotp,
            owner.TotpEnrolledUtc,
            left,
            owner.HasTotp && !deployment.Value.IsInternet,
            CurrentCodeRule.Applies(owner, request.SessionAuthMethod),
            passkeyCount);
    }
}