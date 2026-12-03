// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Self-committing access to the MCP call log: rows are added, counted per token and swept after the retention time. Nothing in it is
/// ever read back as content, because a row holds none.
/// </summary>
public interface IMcpCallLogRepository
{
    Task AddAsync(McpCallLogEntry entry, CancellationToken cancellationToken);

    /// <summary>The number of calls per token since <paramref name="sinceUtc"/>; a token without a call is absent.</summary>
    /// <param name="sinceUtc">The start of the window</param>
    Task<IReadOnlyDictionary<Guid, int>> CountPerTokenSinceAsync(DateTime sinceUtc, CancellationToken cancellationToken);

    /// <summary>Deletes the rows older than <paramref name="cutoffUtc"/> and returns how many.</summary>
    /// <param name="cutoffUtc">Rows that occurred before this moment are removed</param>
    Task<int> DeleteOlderThanAsync(DateTime cutoffUtc, CancellationToken cancellationToken);
}
