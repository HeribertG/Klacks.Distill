// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Sets or clears "done" or "kept open" on the note of a message reference. Clearing "done" reopens the note: when its message was
/// read, moved or deleted in its source, it is also kept open, so it really goes back to Open (owner decision of 2026-12-08). The undo of a
/// "done" just set clears only "done" and so restores the exact earlier state. The time comes from <see cref="TimeProvider"/> (UTC),
/// not from the configured time zone, so the route keeps working when that is invalid.
/// </summary>
/// <param name="repository">Writes the fact</param>
/// <param name="timeProvider">The time of a set</param>
public sealed class SetNoteFactCommandHandler(INoteStateRepository repository, TimeProvider timeProvider)
    : IRequestHandler<SetNoteFactCommand, NoteFactResult>
{
    public async Task<NoteFactResult> Handle(SetNoteFactCommand request, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var written = request is { Fact: NoteFact.Done, Set: false, Undo: false }
            ? await repository.ReopenAsync(request.MessageRefId, now, cancellationToken)
            : await repository.SetFactAsync(request.MessageRefId, request.Fact, request.Set ? now : null, cancellationToken);
        return written ? NoteFactResult.Changed : NoteFactResult.UnknownNote;
    }
}
