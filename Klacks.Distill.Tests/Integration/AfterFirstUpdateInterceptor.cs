// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// Runs an action once, right after the first <c>UPDATE</c> of the intercepted context has run and committed: a hook between the first
/// and the second statement of a wrong pairing attempt, used to send a competing attempt through another context in between.
/// </summary>
/// <param name="action">The competing attempt, sent through another context</param>
internal sealed class AfterFirstUpdateInterceptor(Func<Task> action) : DbCommandInterceptor
{
    private const string UpdateMarker = "UPDATE";

    internal bool Fired { get; private set; }

    public override async ValueTask<int> NonQueryExecutedAsync(
        DbCommand command, CommandExecutedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        if (!Fired && command.CommandText.TrimStart().StartsWith(UpdateMarker, StringComparison.OrdinalIgnoreCase))
        {
            Fired = true;
            await action();
        }

        return result;
    }
}
