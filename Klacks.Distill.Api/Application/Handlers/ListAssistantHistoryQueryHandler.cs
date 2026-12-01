// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Resources;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Reads the assistant thread within the retention time, at most <see cref="AssistantDefaults.MaxHistoryItemsRead"/> messages, the
/// newest of them, oldest first.
/// </summary>
/// <param name="repository">Reads the stored messages</param>
public sealed class ListAssistantHistoryQueryHandler(IAssistantHistoryRepository repository)
    : IRequestHandler<ListAssistantHistoryQuery, IReadOnlyList<AssistantHistoryItem>>
{
    public async Task<IReadOnlyList<AssistantHistoryItem>> Handle(ListAssistantHistoryQuery request, CancellationToken cancellationToken)
    {
        var messages = await repository.ListAsync(AssistantDefaults.MaxHistoryItemsRead, cancellationToken);
        return messages.Select(message => new AssistantHistoryItem(message.Id, message.Role, message.Content, message.CreatedUtc)).ToList();
    }
}
