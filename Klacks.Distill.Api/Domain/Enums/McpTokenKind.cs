// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// How an MCP access token came to be. <c>Personal</c> is a token the owner created in the settings; <c>OAuth</c> is reserved for the
/// internet connection of a later delivery. Stored as a small integer: append new values at the end, never renumber.
/// </summary>
public enum McpTokenKind : short
{
    Personal = 0,
    OAuth = 1,
}
