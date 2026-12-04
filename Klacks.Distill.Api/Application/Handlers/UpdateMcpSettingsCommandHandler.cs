// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Stores the MCP main switch. Nothing is written in the internet mode (MCP waits for its own sign-in there) or when the
/// installation's configuration forbids MCP.
/// </summary>
/// <param name="settings">Writes the switch</param>
/// <param name="options">The <c>Distill:Mcp</c> configuration</param>
/// <param name="deployment">The <c>Distill:Deployment</c> configuration</param>
/// <param name="time">Names the time of the change</param>
public sealed class UpdateMcpSettingsCommandHandler(
    IMcpSettingsRepository settings, IOptions<McpOptions> options, IOptions<DeploymentOptions> deployment, TimeProvider time)
    : IRequestHandler<UpdateMcpSettingsCommand, UpdateMcpSettingsResult>
{
    public async Task<UpdateMcpSettingsResult> Handle(UpdateMcpSettingsCommand request, CancellationToken cancellationToken)
    {
        if (deployment.Value.IsInternet)
        {
            return UpdateMcpSettingsResult.NotAvailableInInternetMode;
        }

        if (!options.Value.Allowed)
        {
            return UpdateMcpSettingsResult.DisabledByConfiguration;
        }

        await settings.SetEnabledAsync(request.Input.Enabled, time.GetUtcNow().UtcDateTime, cancellationToken);
        return UpdateMcpSettingsResult.Updated;
    }
}
