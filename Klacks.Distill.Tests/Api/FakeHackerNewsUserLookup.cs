// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// Stands in for the Hacker News user check: answers <see cref="Result"/> (found by default) and records every name it was asked for.
/// Never contacts Hacker News.
/// </summary>
internal sealed class FakeHackerNewsUserLookup : IHackerNewsUserLookup
{
    internal HackerNewsUserCheckKind Result { get; set; } = HackerNewsUserCheckKind.Found;

    internal ConcurrentQueue<string> CheckedNames { get; } = new();

    public Task<HackerNewsUserCheckKind> CheckAsync(Guid accountId, string userName, CancellationToken cancellationToken)
    {
        CheckedNames.Enqueue(userName);
        return Task.FromResult(Result);
    }
}
