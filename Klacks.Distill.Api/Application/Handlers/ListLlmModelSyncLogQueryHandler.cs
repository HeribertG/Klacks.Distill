// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Lists the model update log, newest first. Every name in it was cleaned before it was stored; an error kind is a fixed category.
/// </summary>
/// <param name="syncLog">Reads the log</param>
public sealed class ListLlmModelSyncLogQueryHandler(ILlmModelSyncLogRepository syncLog)
    : IRequestHandler<ListLlmModelSyncLogQuery, List<LlmModelSyncLogEntry>>
{
    public async Task<List<LlmModelSyncLogEntry>> Handle(ListLlmModelSyncLogQuery request, CancellationToken cancellationToken)
    {
        var logs = await syncLog.ListNewestAsync(request.Limit, cancellationToken);
        return logs
            .Select(log => new LlmModelSyncLogEntry(
                log.Id, log.ProviderId, log.ProviderName, log.SyncedUtc, log.NewModelsCount, log.FailedModelsCount,
                log.DeactivatedModelsCount, log.NewModelNames, log.FailedModelNames, log.DeactivatedModelNames,
                log.ModelTestResults
                    .Select(result => new LlmModelTestResultEntry(
                        result.ApiModelId, result.ModelName, result.Passed, result.ErrorKind, result.DurationMs))
                    .ToList()))
            .ToList();
    }
}
