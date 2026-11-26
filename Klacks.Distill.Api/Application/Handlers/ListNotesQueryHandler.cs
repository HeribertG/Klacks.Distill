// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Lists the newest notes with the header data of their messages.
/// </summary>
/// <param name="repository">Reads notes and message references</param>
public sealed class ListNotesQueryHandler(IMessageRepository repository) : IRequestHandler<ListNotesQuery, List<NoteListItem>>
{
    public Task<List<NoteListItem>> Handle(ListNotesQuery request, CancellationToken cancellationToken) =>
        repository.ListNotesAsync(PipelineDefaults.NoteListLimit, cancellationToken);
}
