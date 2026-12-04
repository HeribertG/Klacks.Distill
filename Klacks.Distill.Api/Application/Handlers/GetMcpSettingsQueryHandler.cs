// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Reads the MCP main switch (off when nothing is stored) and whether the installation's configuration allows MCP at all. A switch that
/// is stored on while the configuration forbids MCP, or in the internet mode, is reported as off.
/// </summary>
/// <param name="settings">Reads the switch</param>
/// <param name="options">The <c>Distill:Mcp</c> configuration</param>
/// <param name="deployment">The <c>Distill:Deployment</c> configuration</param>
public sealed class GetMcpSettingsQueryHandler(IMcpSettingsReader settings, IOptions<McpOptions> options, IOptions<DeploymentOptions> deployment)
    : IRequestHandler<GetMcpSettingsQuery, McpSettingsSummary>
{
    public async Task<McpSettingsSummary> Handle(GetMcpSettingsQuery request, CancellationToken cancellationToken)
    {
        var allowed = options.Value.Allowed;
        var internet = deployment.Value.IsInternet;
        var enabled = allowed && !internet && await settings.IsEnabledAsync(cancellationToken);
        return new McpSettingsSummary(enabled, allowed, internet);
    }
}
