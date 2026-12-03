// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Application.Mcp;

/// <summary>
/// The time limits of one MCP call: how long a call of a token waits for the call of the same token that is still running, and how long
/// a call may run once it has started. The run limit is cooperative: it cancels the token the skill and its database calls receive, so
/// a step that does not observe the token is not stopped and the call answers TimedOut only when that step returns. <see cref="Default"/> holds the values of <see cref="McpDefaults"/>; a test registers shorter ones.
/// </summary>
/// <param name="GateWait">The longest wait for the previous call of the same token</param>
/// <param name="CallTimeout">The longest run of one call</param>
public sealed record McpCallLimits(TimeSpan GateWait, TimeSpan CallTimeout)
{
    public static McpCallLimits Default { get; } =
        new(TimeSpan.FromSeconds(McpDefaults.CallGateWaitSeconds), TimeSpan.FromSeconds(McpDefaults.CallTimeoutSeconds));
}
