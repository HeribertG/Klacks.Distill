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
/// is stored on while the configuration forbids MCP is reported as off.
/// </summary>
/// <param name="settings">Reads the switch</param>
/// <param name="options">The <c>Distill:Mcp</c> configuration</param>
public sealed class GetMcpSettingsQueryHandler(IMcpSettingsReader settings, IOptions<McpOptions> options)
    : IRequestHandler<GetMcpSettingsQuery, McpSettingsSummary>
{
    public async Task<McpSettingsSummary> Handle(GetMcpSettingsQuery request, CancellationToken cancellationToken)
    {
        var allowed = options.Value.Allowed;
        return new McpSettingsSummary(allowed && await settings.IsEnabledAsync(cancellationToken), allowed);
    }
}
