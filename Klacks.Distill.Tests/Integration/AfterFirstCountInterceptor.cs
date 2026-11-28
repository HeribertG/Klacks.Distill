// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// Runs an action once, right after the first <c>COUNT</c> query of the intercepted context has run and before its result is read:
/// a hook between the count of "mark all shown done" and its update, used to commit a competing write in between.
/// </summary>
/// <param name="action">The competing write, committed through another context</param>
internal sealed class AfterFirstCountInterceptor(Func<Task> action) : DbCommandInterceptor
{
    private const string CountMarker = "count(";

    internal bool Fired { get; private set; }

    public override async ValueTask<DbDataReader> ReaderExecutedAsync(
        DbCommand command, CommandExecutedEventData eventData, DbDataReader result, CancellationToken cancellationToken = default)
    {
        await FireOnceAsync(command);
        return result;
    }

    public override async ValueTask<object?> ScalarExecutedAsync(
        DbCommand command, CommandExecutedEventData eventData, object? result, CancellationToken cancellationToken = default)
    {
        await FireOnceAsync(command);
        return result;
    }

    private async Task FireOnceAsync(DbCommand command)
    {
        if (!Fired && command.CommandText.Contains(CountMarker, StringComparison.OrdinalIgnoreCase))
        {
            Fired = true;
            await action();
        }
    }
}
