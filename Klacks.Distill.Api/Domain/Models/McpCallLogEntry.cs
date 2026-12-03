// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// One MCP call, in <c>mcp_call_log</c>: when, which token, the method, the catalogue tool name (or the word unknown, never what the
/// caller sent), the outcome code, the duration, the length of the result, whether it was masked and the protocol era. It holds no
/// argument, no result, no client text and no address.
/// </summary>
public class McpCallLogEntry
{
    public Guid Id { get; set; }

    public DateTime OccurredUtc { get; set; }

    public Guid? TokenId { get; set; }

    public McpCallMethod Method { get; set; }

    [MaxLength(FieldLimits.McpToolNameLength)]
    public string? Tool { get; set; }

    public McpCallOutcome Outcome { get; set; }

    public int DurationMs { get; set; }

    public int ResultChars { get; set; }

    public bool Masked { get; set; }

    public McpProtocolEra ProtocolEra { get; set; }
}
