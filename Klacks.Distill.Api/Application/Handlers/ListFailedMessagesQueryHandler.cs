// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Lists the messages that were given up after the last attempt, newest first, so a skipped mail is visible.
/// </summary>
/// <param name="repository">Reads message references</param>
public sealed class ListFailedMessagesQueryHandler(IMessageRepository repository)
    : IRequestHandler<ListFailedMessagesQuery, List<FailedMessageItem>>
{
    public Task<List<FailedMessageItem>> Handle(ListFailedMessagesQuery request, CancellationToken cancellationToken) =>
        repository.ListFailedAsync(PipelineDefaults.FailedListLimit, cancellationToken);
}
