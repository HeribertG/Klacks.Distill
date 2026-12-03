// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// How a logged MCP call ended, as a fixed code (never a message). Stored as a small integer: append new values at the end, never renumber.
/// </summary>
public enum McpCallOutcome : short
{
    Ok = 0,
    ToolFailed = 1,
    UnknownTool = 2,
    InvalidParameter = 3,
    PseudonymRefused = 4,
    ResultWithheld = 5,
    Truncated = 6,
    TimedOut = 7,
    Busy = 8,
    ResourceNotFound = 9,
    Failed = 10,
}
