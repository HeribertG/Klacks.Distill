// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// Commits a competing source account through a separate context right before the intercepted context saves, once. Used to put a
/// row into the database after a repository's duplicate check has passed and before its insert runs, so only the unique index can
/// decide.
/// </summary>
/// <param name="competitor">The row committed before the first intercepted save</param>
internal sealed class CompetingRowInterceptor(SourceAccount competitor) : SaveChangesInterceptor
{
    internal bool Fired { get; private set; }

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (!Fired)
        {
            Fired = true;
            await using var other = TestDatabase.CreateContext();
            other.SourceAccounts.Add(competitor);
            await other.SaveChangesAsync(cancellationToken);
        }

        return result;
    }
}
