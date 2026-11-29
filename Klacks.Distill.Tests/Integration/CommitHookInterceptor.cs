// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// Runs a test hook right before a transaction commits and right after it committed, so a test can fail the commit, lose its answer
/// or move the fake clock across a deadline at exactly that point. Records how often each hook ran.
/// </summary>
internal sealed class CommitHookInterceptor : DbTransactionInterceptor
{
    internal Func<CancellationToken, Task>? BeforeCommit { get; set; }

    internal Func<CancellationToken, Task>? AfterCommit { get; set; }

    internal int Commits { get; private set; }

    public override async ValueTask<InterceptionResult> TransactionCommittingAsync(
        DbTransaction transaction, TransactionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
    {
        if (BeforeCommit is { } hook)
        {
            await hook(cancellationToken);
        }

        return result;
    }

    public override async Task TransactionCommittedAsync(
        DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default)
    {
        Commits++;
        if (AfterCommit is { } hook)
        {
            await hook(cancellationToken);
        }
    }
}
