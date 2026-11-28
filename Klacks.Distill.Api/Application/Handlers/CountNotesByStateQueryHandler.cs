// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Counts the notes in each state under the list filters.
/// </summary>
/// <param name="repository">Counts on one snapshot</param>
public sealed class CountNotesByStateQueryHandler(INoteStateRepository repository)
    : IRequestHandler<CountNotesByStateQuery, NoteStateCounts>
{
    public Task<NoteStateCounts> Handle(CountNotesByStateQuery request, CancellationToken cancellationToken) =>
        repository.CountByStateAsync(request.Selection, cancellationToken);
}
