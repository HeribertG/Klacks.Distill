// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Resources;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Mcp;

/// <summary>
/// Takes the accounts whose effective mode is <see cref="SourceProcessingMode.NotifyOnly"/> out of an account list before it reaches a
/// connected tool, and counts the list again. The owner's own assistant still lists them; over MCP such an account stays invisible like
/// its notes and messages. Any other result passes as it is.
/// </summary>
public static class McpAccountVisibility
{
    /// <param name="data">The data a skill answered</param>
    public static object? Apply(object? data) =>
        data is AssistantListResult<AssistantAccountItem> accounts
            ? AssistantListResult<AssistantAccountItem>.Of(
                accounts.Items.Where(account => account.EffectiveMode != SourceProcessingMode.NotifyOnly).ToList())
            : data;
}
