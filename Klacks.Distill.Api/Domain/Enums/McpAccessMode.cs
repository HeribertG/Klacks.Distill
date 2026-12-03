// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// What an MCP token may do. <c>Read</c> calls the read skills only; <c>ReadAndPropose</c> is reserved for the delivery that lets an
/// external tool propose an action the owner confirms in Distill. Stored as a small integer: append new values at the end, never renumber.
/// </summary>
public enum McpAccessMode : short
{
    Read = 0,
    ReadAndPropose = 1,
}
