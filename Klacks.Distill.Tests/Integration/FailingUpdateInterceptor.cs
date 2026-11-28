// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// Replaces the first <c>UPDATE</c> the intercepted context sends with a statement that PostgreSQL refuses with a division by zero
/// (<c>22012</c>): a real database error other than a serialization failure, at the moment "mark all shown done" updates.
/// </summary>
internal sealed class FailingUpdateInterceptor : DbCommandInterceptor
{
    private const string UpdateKeyword = "UPDATE";
    private const string DivisionByZero = "SELECT 1/0";

    internal bool Fired { get; private set; }

    public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (!Fired && command.CommandText.StartsWith(UpdateKeyword, StringComparison.Ordinal))
        {
            Fired = true;
            command.CommandText = DivisionByZero;
            command.Parameters.Clear();
        }

        return base.NonQueryExecutingAsync(command, eventData, result, cancellationToken);
    }
}
