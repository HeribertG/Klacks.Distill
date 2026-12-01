// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Exceptions;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// A usage repository that keeps the writes of a test and can be told to refuse them the way the database does.
/// </summary>
internal sealed class RecordingUsageRepository : ILlmUsageRepository
{
    internal int StoredTokens { get; set; }

    internal bool RefuseWrites { get; set; }

    internal List<(DateOnly Day, int Input, int Output, CancellationToken Token)> Added { get; } = [];

    public Task<int> GetTotalTokensAsync(DateOnly day, CancellationToken cancellationToken) => Task.FromResult(StoredTokens);

    public Task<int> GetWebSearchCountAsync(DateOnly day, CancellationToken cancellationToken) => Task.FromResult(0);

    public Task AddAsync(DateOnly day, int inputTokens, int outputTokens, CancellationToken cancellationToken)
    {
        if (RefuseWrites)
        {
            throw new UsageStorageException(new InvalidOperationException());
        }

        Added.Add((day, inputTokens, outputTokens, cancellationToken));
        StoredTokens += inputTokens + outputTokens;
        return Task.CompletedTask;
    }

    public Task AddWebSearchAsync(DateOnly day, int inputTokens, int outputTokens, CancellationToken cancellationToken) =>
        throw new NotSupportedException();
}
