// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Presentation.Mcp;

/// <summary>
/// What the MCP principal of a request says about its token.
/// </summary>
/// <param name="TokenId">The id of the token row</param>
/// <param name="AccessMode">What the token may do</param>
/// <param name="Masking">Whether its results are pseudonymised</param>
public sealed record McpTokenClaims(Guid TokenId, McpAccessMode AccessMode, McpMasking Masking);
