// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Lists one page of notes, filtered and ordered by the filter, and adds to each the link that opens its message in the original
/// application, computed now from stored ids (null where the source kind has no builder or an id is missing).
/// </summary>
/// <param name="repository">Reads notes, message references and their link sources</param>
/// <param name="links">Builds the open links per source kind</param>
public sealed class ListNotesQueryHandler(IMessageRepository repository, NoteLinkResolver links)
    : IRequestHandler<ListNotesQuery, PagedList<NoteListItem>>
{
    public async Task<PagedList<NoteListItem>> Handle(ListNotesQuery request, CancellationToken cancellationToken)
    {
        var page = await repository.ListNotesAsync(request.Filter, cancellationToken);
        var sources = await repository.ListLinkSourcesAsync(page.Items.Select(item => item.MessageRefId).ToList(), cancellationToken);
        var items = page.Items.Select(item => item with { OpenUrl = links.For(sources.GetValueOrDefault(item.MessageRefId)) }).ToList();
        return page with { Items = items };
    }
}
