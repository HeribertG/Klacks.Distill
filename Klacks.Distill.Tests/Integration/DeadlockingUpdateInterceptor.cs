// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// Replaces the first <c>UPDATE</c> the intercepted context sends with a statement that PostgreSQL ends with the error code of a
/// detected deadlock (<c>40P01</c>), as a concurrent purge batch deleting the same notes in another order can cause, at the moment
/// "mark all shown done" updates.
/// </summary>
internal sealed class DeadlockingUpdateInterceptor : DbCommandInterceptor
{
    private const string UpdateKeyword = "UPDATE";
    private const string RaiseDeadlock = "DO $$ BEGIN RAISE EXCEPTION 'deadlock detected' USING ERRCODE = '40P01'; END $$";

    internal bool Fired { get; private set; }

    public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (!Fired && command.CommandText.StartsWith(UpdateKeyword, StringComparison.Ordinal))
        {
            Fired = true;
            command.CommandText = RaiseDeadlock;
            command.Parameters.Clear();
        }

        return base.NonQueryExecutingAsync(command, eventData, result, cancellationToken);
    }
}
