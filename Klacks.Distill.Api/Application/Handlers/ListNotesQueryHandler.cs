// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Lists one page of notes, filtered and ordered by the filter.
/// </summary>
/// <param name="repository">Reads notes and message references</param>
public sealed class ListNotesQueryHandler(IMessageRepository repository) : IRequestHandler<ListNotesQuery, PagedList<NoteListItem>>
{
    public Task<PagedList<NoteListItem>> Handle(ListNotesQuery request, CancellationToken cancellationToken) =>
        repository.ListNotesAsync(request.Filter, cancellationToken);
}
