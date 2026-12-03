// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Mcp;

/// <summary>
/// What a call needs to know about the token that makes it: its id, what it may do, how its results are masked and which protocol era
/// the request belongs to. Only a token created as unmasked is not masked; every other value masks.
/// </summary>
/// <param name="TokenId">The id of the token row</param>
/// <param name="AccessMode">What the token may do</param>
/// <param name="Masking">Whether its results are pseudonymised</param>
/// <param name="Era">The protocol era of the request</param>
public sealed record McpCallContext(Guid TokenId, McpAccessMode AccessMode, McpMasking Masking, McpProtocolEra Era)
{
    public bool IsMasked => Masking != McpMasking.Unmasked;
}
