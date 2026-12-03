// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Mcp;

/// <summary>
/// What the body of a recorded call tells the recorder about its end: how it ended, the catalogue tool name (null for a call that is not
/// a tool call) and the length of its result. It starts as <see cref="McpCallOutcome.Failed"/>, so a call that ends by an exception is
/// logged as failed without the body saying so.
/// </summary>
public sealed class McpCallReport
{
    public McpCallOutcome Outcome { get; set; } = McpCallOutcome.Failed;

    public string? Tool { get; set; }

    public int ResultChars { get; set; }
}
