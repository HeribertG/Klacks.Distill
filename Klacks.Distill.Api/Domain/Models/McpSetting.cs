// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// The single row of <c>mcp_setting</c> (<see cref="SingleRowIds.McpSetting"/>): whether external AI tools may use the MCP endpoint.
/// No row means off, the default.
/// </summary>
public class McpSetting
{
    public int Id { get; set; }

    public bool Enabled { get; set; }

    public DateTime UpdatedUtc { get; set; }
}
