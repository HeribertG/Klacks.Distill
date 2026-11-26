// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Lists the messages stored as bulk mail, newest first, so that a message the pre-check or the header detection filed away is visible.
/// </summary>
/// <param name="repository">Reads message references</param>
public sealed class ListBulkMessagesQueryHandler(IMessageRepository repository)
    : IRequestHandler<ListBulkMessagesQuery, List<BulkMessageItem>>
{
    public Task<List<BulkMessageItem>> Handle(ListBulkMessagesQuery request, CancellationToken cancellationToken) =>
        repository.ListBulkAsync(PipelineDefaults.BulkListLimit, cancellationToken);
}
