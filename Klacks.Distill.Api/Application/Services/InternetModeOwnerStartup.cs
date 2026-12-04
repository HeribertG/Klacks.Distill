// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// The part of the start of the internet mode that needs the database, run once after the migration: while no owner exists it issues
/// the one-time setup code. This is the extension point for the start conditions of later deliveries that depend on the owner row
/// (delivery L4: an existing owner without TOTP stops the start). The local mode does nothing here.
/// </summary>
/// <param name="owners">Reads whether an owner exists</param>
/// <param name="setupCode">Issues the setup code</param>
/// <param name="options">The section <c>Distill:Deployment</c></param>
public sealed class InternetModeOwnerStartup(IOwnerAccountRepository owners, ISetupCodeGate setupCode, IOptions<DeploymentOptions> options)
{
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        if (!options.Value.IsInternet)
        {
            return;
        }

        if (await owners.FindAsync(cancellationToken) is null)
        {
            setupCode.Issue();
        }
    }
}
