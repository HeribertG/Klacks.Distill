// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Reads one page of the sign-in log for the owner and marks the rows of the asking session. The session ids stay in the repository.
/// </summary>
/// <param name="events">Reads the log</param>
public sealed class ListSignInEventsQueryHandler(ISignInEventRepository events)
    : IRequestHandler<ListSignInEventsQuery, PagedList<SignInEventResource>>
{
    public async Task<PagedList<SignInEventResource>> Handle(ListSignInEventsQuery request, CancellationToken cancellationToken)
    {
        var page = await events.ListAsync(request.Filter.Page, request.Filter.PageSize, cancellationToken);
        return new PagedList<SignInEventResource>(
            page.Items
                .Select(entry => new SignInEventResource(
                    entry.OccurredUtc,
                    entry.Kind,
                    entry.Outcome,
                    entry.Method,
                    entry.Ip,
                    entry.DevicePlatform,
                    entry.DeviceBrowser,
                    entry.SessionId == request.CurrentSessionId))
                .ToList(),
            page.TotalCount,
            page.Page,
            page.PageSize);
    }
}
