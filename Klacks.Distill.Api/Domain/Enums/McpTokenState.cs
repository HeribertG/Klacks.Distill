// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// Where an MCP access token stands at a moment: usable, past its expiry, or revoked by the owner (a revocation wins over an expiry).
/// </summary>
public enum McpTokenState
{
    Active,
    Expired,
    Revoked,
}
