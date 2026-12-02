// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Actions;
using Klacks.Distill.Api.Application.Assistant.Resources;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Reads the audit of the assistant's actions within the retention time, newest first, at most
/// <see cref="AssistantDefaults.MaxHistoryItemsRead"/> entries.
/// </summary>
/// <param name="repository">Reads the audit</param>
public sealed class ListAssistantActionsQueryHandler(IAssistantActionLogRepository repository)
    : IRequestHandler<ListAssistantActionsQuery, IReadOnlyList<AssistantActionLogItem>>
{
    public async Task<IReadOnlyList<AssistantActionLogItem>> Handle(ListAssistantActionsQuery request, CancellationToken cancellationToken)
    {
        var entries = await repository.ListAsync(AssistantDefaults.MaxHistoryItemsRead, cancellationToken);
        return entries.Select(entry => new AssistantActionLogItem(
                entry.Id, entry.CreatedUtc, entry.Kind, entry.Origin, entry.Outcome, entry.TargetCount, entry.TargetIds,
                entry.BeforeValue, entry.AfterValue, entry.UndoneBy is not null, AssistantActionUndoRule.CanTry(entry)))
            .ToList();
    }
}
