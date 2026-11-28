// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Sets or clears "done" or "kept open" on the note of a message reference. The time comes from <see cref="TimeProvider"/> (UTC),
/// not from the configured time zone, so the route keeps working when that is invalid.
/// </summary>
/// <param name="repository">Writes the fact</param>
/// <param name="timeProvider">The time of a set</param>
public sealed class SetNoteFactCommandHandler(INoteStateRepository repository, TimeProvider timeProvider)
    : IRequestHandler<SetNoteFactCommand, NoteFactResult>
{
    public async Task<NoteFactResult> Handle(SetNoteFactCommand request, CancellationToken cancellationToken)
    {
        DateTime? setUtc = request.Set ? timeProvider.GetUtcNow().UtcDateTime : null;
        var written = await repository.SetFactAsync(request.MessageRefId, request.Fact, setUtc, cancellationToken);
        return written ? NoteFactResult.Changed : NoteFactResult.UnknownNote;
    }
}
