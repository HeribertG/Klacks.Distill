// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// Whether the results an MCP token receives are pseudonymised. <c>Masked</c> is the default, also when the assistant's own model runs
/// locally; <c>Unmasked</c> is chosen once, when the token is created. Stored as a small integer: append new values at the end,
/// never renumber.
/// </summary>
public enum McpMasking : short
{
    Masked = 0,
    Unmasked = 1,
}
