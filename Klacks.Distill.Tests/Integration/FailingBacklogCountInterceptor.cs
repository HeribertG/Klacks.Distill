// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// Makes the first command that raises an account's chat backlog count fail, once, before it reaches the database. Used to break a
/// backlog reference's store after its insert was sent and before its transaction is committed.
/// </summary>
internal sealed class FailingBacklogCountInterceptor : DbCommandInterceptor
{
    private const string CountColumn = "chat_backlog_taken";
    private const string UpdateKeyword = "UPDATE";
    private const string FailureMessage = "The backlog count could not be raised";

    internal bool Fired { get; private set; }

    public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (!Fired
            && command.CommandText.Contains(UpdateKeyword, StringComparison.Ordinal)
            && command.CommandText.Contains(CountColumn, StringComparison.Ordinal))
        {
            Fired = true;
            throw new InvalidOperationException(FailureMessage);
        }

        return base.NonQueryExecutingAsync(command, eventData, result, cancellationToken);
    }
}
