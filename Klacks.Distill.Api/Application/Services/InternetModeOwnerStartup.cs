// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// The part of the start of the internet mode that needs the database, run once after the migration: while no owner exists it issues
/// the one-time setup code; when an owner exists without a confirmed authenticator it stops the start (login design §10.1: the way in
/// with password and authenticator code must always work, and the internet mode never signs in on the password alone). Such an owner
/// comes from the local mode: set up the authenticator there first, or run <c>reset-password.ps1</c> and set up again. The local mode
/// does nothing here.
/// </summary>
/// <param name="owners">Reads whether an owner exists</param>
/// <param name="setupCode">Issues the setup code</param>
/// <param name="options">The section <c>Distill:Deployment</c></param>
public sealed class InternetModeOwnerStartup(IOwnerAccountRepository owners, ISetupCodeGate setupCode, IOptions<DeploymentOptions> options)
{
    public const string OwnerWithoutTotpProblem =
        "The internet mode needs an authenticator for the existing owner, and none is set up. Set it up in the local mode first, or run reset-password.ps1 and set up again with the setup code.";

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        if (!options.Value.IsInternet)
        {
            return;
        }

        var owner = await owners.FindAsync(cancellationToken);
        if (owner is null)
        {
            setupCode.Issue();
            return;
        }

        if (!owner.HasTotp)
        {
            throw new InvalidOperationException(OwnerWithoutTotpProblem);
        }
    }
}
