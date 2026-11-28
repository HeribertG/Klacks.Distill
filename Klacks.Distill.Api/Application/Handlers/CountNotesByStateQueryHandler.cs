// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Counts the notes in each state under the list filters, up to the list time. The list time is read from
/// <see cref="TimeProvider"/> (UTC, whole milliseconds) before the repository opens its transaction, so it is never later than the
/// snapshot the counts read: a note created after it is in no count and can never be marked by a bulk that sends it back.
/// </summary>
/// <param name="repository">Counts on one snapshot</param>
/// <param name="timeProvider">The list time</param>
public sealed class CountNotesByStateQueryHandler(INoteStateRepository repository, TimeProvider timeProvider)
    : IRequestHandler<CountNotesByStateQuery, NoteStateCounts>
{
    public Task<NoteStateCounts> Handle(CountNotesByStateQuery request, CancellationToken cancellationToken) =>
        repository.CountByStateAsync(request.Selection, ListedInstant.Now(timeProvider), cancellationToken);
}
