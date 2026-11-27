// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Microsoft.AspNetCore.Mvc;

namespace Klacks.Distill.Api.Presentation.Controllers;

/// <summary>
/// The distilled notes, one page at a time: by default the most important first; filters for importance, kind, account, deadline and a text search.
/// </summary>
/// <param name="mediator">Dispatches queries</param>
[ApiController]
[Route("api/notes")]
public sealed class NotesController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public Task<PagedList<NoteListItem>> List([FromQuery] NoteListFilter filter, CancellationToken cancellationToken) =>
        mediator.Send(new ListNotesQuery(filter), cancellationToken);
}
