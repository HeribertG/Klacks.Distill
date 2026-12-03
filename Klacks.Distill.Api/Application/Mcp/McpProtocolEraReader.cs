// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Mcp;

/// <summary>
/// Tells the two protocol eras of a request apart by its protocol version: a version of revision 2026-07-28 or later (a date that sorts
/// at or after it) is <see cref="McpProtocolEra.Modern"/>, an earlier one or none is <see cref="McpProtocolEra.Legacy"/>.
/// </summary>
public static class McpProtocolEraReader
{
    /// <param name="protocolVersion">The protocol version of the request, or null when the request carries none</param>
    public static McpProtocolEra Read(string? protocolVersion) =>
        protocolVersion is not null && string.CompareOrdinal(protocolVersion, McpDefaults.FirstModernProtocolVersion) >= 0
            ? McpProtocolEra.Modern
            : McpProtocolEra.Legacy;
}
