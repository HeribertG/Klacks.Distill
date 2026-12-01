// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Execution-time check that a skill the model calls is part of the toolset the turn offered. A name taken from the conversation
/// history, from a tool result or from an injected instruction is rejected with an instructive result instead of running. The
/// check is against the full offered toolset and fails closed: an empty toolset rejects every call. The log carries only a count,
/// never the name the model chose. Ported from Klacks.Api without the observe mode and the skill-name aliases.
/// @param functionCalls - The calls of the current round, in the order the model made them
/// @param offeredNames - Names of the skills the turn offered
/// @param logger - Receives one warning per round that held rejected calls
/// </summary>

using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Services.Assistant.Providers;

namespace Klacks.Distill.Api.Domain.Services.Assistant;

internal static class ToolsetMembershipGuard
{
    internal static List<LLMFunctionCall> Apply(
        List<LLMFunctionCall> functionCalls,
        IReadOnlyList<string> offeredNames,
        ILogger logger)
    {
        var offered = new HashSet<string>(offeredNames, StringComparer.OrdinalIgnoreCase);
        var executable = new List<LLMFunctionCall>(functionCalls.Count);
        var rejected = 0;

        foreach (var call in functionCalls)
        {
            if (!string.IsNullOrWhiteSpace(call.FunctionName) && offered.Contains(call.FunctionName))
            {
                executable.Add(call);
                continue;
            }

            call.IsOutsideToolset = true;
            call.IsRejectedOutsideToolset = true;
            call.Success = false;
            call.Result = ToolsetMembershipConstants.RejectedResult;
            rejected++;
        }

        if (rejected > 0)
        {
            logger.LogWarning(
                "The model called {RejectedCount} skill(s) outside the offered toolset of {ToolsetSize}; they were rejected",
                rejected, offered.Count);
        }

        return executable;
    }
}
