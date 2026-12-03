// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Mcp;

/// <summary>
/// The fixed codes the MCP bridge adds to the codes the skills already answer with (InvalidParameter, InvalidId, PseudonymRefused,
/// SkillFailed and the like): a tool name the token cannot call and a call that ran too long. A code never carries a received value.
/// </summary>
public static class McpErrorCodes
{
    public const string UnknownTool = "UnknownTool";
    public const string TimedOut = "TimedOut";
}
