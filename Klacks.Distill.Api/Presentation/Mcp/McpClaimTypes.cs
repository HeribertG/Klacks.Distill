// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Presentation.Mcp;

/// <summary>
/// The name of the MCP token sign-in scheme and the claims a signed-in MCP principal carries: the token id, its access mode and its
/// masking (enum names). The principal carries no name of the owner.
/// </summary>
public static class McpClaimTypes
{
    public const string Scheme = "DistillMcpToken";
    public const string TokenId = "distill_mcp_token_id";
    public const string AccessMode = "access_mode";
    public const string Masking = "masking";
}
