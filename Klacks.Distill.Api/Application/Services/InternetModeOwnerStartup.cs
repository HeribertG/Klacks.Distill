// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// The part of the start of the internet mode that needs the database, run once after the migration: while no owner exists it issues
/// the one-time setup code (a code still in its file is kept, so the setup link survives the restart); when an owner exists it retires
/// a code file that was left over (a delete that failed after the setup, a restored copy), and when that owner has neither a confirmed
/// authenticator nor a passkey it stops the start (login design
/// §10.1: the internet mode never signs in on the password alone, so a second way in must exist; since the owner decision 2026-12-07 the
/// setup sets up either the authenticator app or a passkey). Such an owner comes from the local mode: set up the authenticator there
/// first, or reset the owner and set up again. The local mode does nothing here.
/// </summary>
/// <param name="owners">Reads whether an owner exists</param>
/// <param name="passkeys">Reads whether the owner has a passkey</param>
/// <param name="setupCode">Issues the setup code, or retires a left-over one</param>
/// <param name="options">The section <c>Distill:Deployment</c></param>
public sealed class InternetModeOwnerStartup(
    IOwnerAccountRepository owners, IOwnerPasskeyRepository passkeys, ISetupCodeGate setupCode, IOptions<DeploymentOptions> options)
{
    public const string OwnerWithoutSecondFactorProblem =
        "The internet mode needs an authenticator or a passkey for the existing owner, and neither is set up. Set up the authenticator in the local mode first, or reset the owner and set up again with the setup link.";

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

        setupCode.Retire();

        if (!owner.HasTotp && (await passkeys.ListAsync(cancellationToken)).Count == 0)
        {
            throw new InvalidOperationException(OwnerWithoutSecondFactorProblem);
        }
    }
}
