// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Lists one page of notes, filtered and ordered by the filter, and adds to each the link that opens its message in the original
/// application, computed now from stored ids (null where the source kind has no builder or an id is missing). The link, its kind and
/// the way the UI gets it come only from <see cref="NoteLinkResolver.LinkFor"/>. While the retention purge is switched on, a note
/// whose 90 days are over is not listed from that second on, also before the next purge run has deleted it; with the purge off every
/// note is listed. It names the service of a Verified mail from <see cref="KnownServices"/> at read time and gives the fixed entry
/// page of that service next to the unchanged link to the mail; a forged mail gets neither name nor entry page, so no client can
/// show it as a service label or send the user to a service on its word.
/// </summary>
/// <param name="repository">Reads notes, message references and their link sources</param>
/// <param name="links">Builds the open links per source kind</param>
/// <param name="timeProvider">Now, the time at which a note counts as expired</param>
/// <param name="options">The purge switch</param>
public sealed class ListNotesQueryHandler(
    IMessageRepository repository, NoteLinkResolver links, TimeProvider timeProvider, IOptions<DistillOptions> options)
    : IRequestHandler<ListNotesQuery, PagedList<NoteListItem>>
{
    public async Task<PagedList<NoteListItem>> Handle(ListNotesQuery request, CancellationToken cancellationToken)
    {
        DateTime? hideExpiredAtUtc = options.Value.NotePurgeEnabled ? timeProvider.GetUtcNow().UtcDateTime : null;
        var page = await repository.ListNotesAsync(request.Filter, cancellationToken, hideExpiredAtUtc);
        var sources = await repository.ListLinkSourcesAsync(page.Items.Select(item => item.MessageRefId).ToList(), cancellationToken);
        var items = page.Items.Select(item =>
        {
            var link = links.LinkFor(sources.GetValueOrDefault(item.MessageRefId));
            var service = item.ServiceAuthenticity == ServiceAuthenticity.Verified ? KnownServices.ByKey(item.ServiceKey) : null;
            return item with
            {
                OpenUrl = link?.Url, OpenLinkKind = link?.Kind, OpenVia = link?.Via,
                ServiceName = service?.DisplayName, ServiceEntryUrl = service?.EntryUrl,
            };
        }).ToList();
        return page with { Items = items };
    }
}
