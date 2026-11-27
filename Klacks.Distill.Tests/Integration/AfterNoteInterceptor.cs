// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// Runs an action once, right after the first save that stored a note: a hook between two messages of one running pass.
/// </summary>
/// <param name="action">What happens after the first note was stored (for example a mode switch through another context)</param>
internal sealed class AfterNoteInterceptor(Func<Task> action) : SaveChangesInterceptor
{
    private bool _noteInSave;

    internal bool Fired { get; private set; }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        _noteInSave = eventData.Context!.ChangeTracker.Entries<MessageNote>().Any(entry => entry.State == EntityState.Added);
        return ValueTask.FromResult(result);
    }

    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        if (_noteInSave && !Fired)
        {
            Fired = true;
            await action();
        }

        return result;
    }
}
