// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The MCP call log of the pipeline tests, in memory: every row that was added is kept in order, and a test can make the next writes
/// fail to see that a failing log never fails a call.
/// </summary>
internal sealed class InMemoryMcpCallLog : IMcpCallLogRepository
{
    private readonly Lock _gate = new();
    private readonly List<McpCallLogEntry> _entries = [];

    internal bool Failing { get; set; }

    internal IReadOnlyList<McpCallLogEntry> Entries
    {
        get
        {
            lock (_gate)
            {
                return [.. _entries];
            }
        }
    }

    public Task AddAsync(McpCallLogEntry entry, CancellationToken cancellationToken)
    {
        if (Failing)
        {
            throw new InvalidOperationException("The call log is unavailable.");
        }

        lock (_gate)
        {
            _entries.Add(entry);
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyDictionary<Guid, int>> CountPerTokenSinceAsync(DateTime sinceUtc, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            return Task.FromResult<IReadOnlyDictionary<Guid, int>>(_entries
                .Where(entry => entry.TokenId is not null && entry.OccurredUtc >= sinceUtc)
                .GroupBy(entry => entry.TokenId!.Value)
                .ToDictionary(group => group.Key, group => group.Count()));
        }
    }

    public Task<int> DeleteOlderThanAsync(DateTime cutoffUtc, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            return Task.FromResult(_entries.RemoveAll(entry => entry.OccurredUtc < cutoffUtc));
        }
    }
}
