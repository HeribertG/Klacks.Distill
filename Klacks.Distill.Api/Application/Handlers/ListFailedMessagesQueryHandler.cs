// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Lists one page of the messages that were given up after the last attempt, newest first, so a skipped mail is visible.
/// </summary>
/// <param name="repository">Reads message references</param>
public sealed class ListFailedMessagesQueryHandler(IMessageRepository repository)
    : IRequestHandler<ListFailedMessagesQuery, PagedList<FailedMessageItem>>
{
    public Task<PagedList<FailedMessageItem>> Handle(ListFailedMessagesQuery request, CancellationToken cancellationToken) =>
        repository.ListFailedAsync(request.Filter, cancellationToken);
}
