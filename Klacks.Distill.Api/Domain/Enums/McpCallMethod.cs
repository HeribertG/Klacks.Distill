// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// The MCP request method of a logged call. Stored as a small integer: append new values at the end, never renumber.
/// </summary>
public enum McpCallMethod : short
{
    ServerDiscover = 0,
    Initialize = 1,
    ToolsList = 2,
    ToolsCall = 3,
    ResourcesList = 4,
    ResourcesRead = 5,
}
