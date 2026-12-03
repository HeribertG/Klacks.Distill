// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Lists every MCP token, newest first, with its state at the current time and the number of its calls in the last
/// <see cref="McpDefaults.CallCountWindowDays"/> days. The token string and its hash are never part of the answer.
/// </summary>
/// <param name="tokens">Reads the tokens</param>
/// <param name="callLog">Counts the calls per token</param>
/// <param name="time">Names now</param>
public sealed class ListMcpTokensQueryHandler(IMcpTokenRepository tokens, IMcpCallLogRepository callLog, TimeProvider time)
    : IRequestHandler<ListMcpTokensQuery, List<McpTokenSummary>>
{
    public async Task<List<McpTokenSummary>> Handle(ListMcpTokensQuery request, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var listed = await tokens.ListAsync(cancellationToken);
        var calls = await callLog.CountPerTokenSinceAsync(now.AddDays(-McpDefaults.CallCountWindowDays), cancellationToken);

        return listed
            .Select(token => new McpTokenSummary(
                token.Id,
                token.Label,
                token.DisplaySuffix,
                token.Masking,
                token.AccessMode,
                token.StateAt(now),
                token.CreatedUtc,
                token.LastUsedUtc,
                token.ExpiresUtc,
                token.RevokedUtc,
                calls.GetValueOrDefault(token.Id)))
            .ToList();
    }
}
