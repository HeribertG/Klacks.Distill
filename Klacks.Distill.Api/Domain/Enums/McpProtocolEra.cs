// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// The protocol era of a logged MCP call: <c>Modern</c> for a request of revision 2026-07-28 or later (no handshake, per-request
/// metadata), <c>Legacy</c> for a client that opened with <c>initialize</c>. Stored as a small integer: append new values at the end,
/// never renumber.
/// </summary>
public enum McpProtocolEra : short
{
    Modern = 0,
    Legacy = 1,
}
