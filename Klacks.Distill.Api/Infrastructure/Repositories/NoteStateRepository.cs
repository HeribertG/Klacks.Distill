// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Data;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Klacks.Distill.Api.Infrastructure.Repositories;

/// <summary>
/// Writes the owner's two facts on notes and counts notes by state. Each write is one UPDATE of its own column on
/// <c>message_note</c>, filtered by the message reference id only: a pass that writes the <c>source_*</c> columns of the same row at
/// the same moment neither loses nor overwrites anything (two writers, disjoint columns, one row lock). A set keeps a time stored
/// earlier (<c>COALESCE</c>), so a repeated click is harmless. The counts read one snapshot. References are read only through
/// <see cref="NoteRowQuery.All"/> (display only).
/// </summary>
/// <param name="context">Database context of the current scope</param>
public sealed class NoteStateRepository(DistillDbContext context) : INoteStateRepository
{
    public async Task<bool> SetFactAsync(Guid messageRefId, NoteFact fact, DateTime? setUtc, CancellationToken cancellationToken)
    {
        var notes = context.MessageNotes.Where(note => note.MessageRefId == messageRefId);
        var updated = (fact, setUtc) switch
        {
            (NoteFact.Done, null) => await notes.ExecuteUpdateAsync(
                setters => setters.SetProperty(note => note.DoneUtc, (DateTime?)null), cancellationToken),
            (NoteFact.Done, _) => await notes.ExecuteUpdateAsync(
                setters => setters.SetProperty(note => note.DoneUtc, note => note.DoneUtc ?? setUtc), cancellationToken),
            (NoteFact.KeptOpen, null) => await notes.ExecuteUpdateAsync(
                setters => setters.SetProperty(note => note.KeptOpenUtc, (DateTime?)null), cancellationToken),
            (NoteFact.KeptOpen, _) => await notes.ExecuteUpdateAsync(
                setters => setters.SetProperty(note => note.KeptOpenUtc, note => note.KeptOpenUtc ?? setUtc), cancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(fact), fact, null),
        };
        return updated > 0;
    }

    public async Task<NoteStateCounts> CountByStateAsync(NoteSelection selection, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        var rows = NoteRowQuery.Filtered(context, selection);
        var open = await NoteRowQuery.InState(rows, NoteStateFilter.Open).CountAsync(cancellationToken);
        var steppedBack = await NoteRowQuery.InState(rows, NoteStateFilter.SteppedBack).CountAsync(cancellationToken);
        var done = await NoteRowQuery.InState(rows, NoteStateFilter.Done).CountAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new NoteStateCounts(open, steppedBack, done);
    }
}
