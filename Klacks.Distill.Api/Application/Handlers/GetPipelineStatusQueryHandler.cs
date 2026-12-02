// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Builds the pipeline status: the running flag comes from the run gate, so it means exactly that a start would be refused now.
/// </summary>
/// <param name="store">The running and the last pass</param>
/// <param name="gate">Held while any pass runs, whoever started it</param>
/// <param name="schedule">The effective polling switch and interval</param>
public sealed class GetPipelineStatusQueryHandler(IPipelineStatusStore store, IPipelineRunGate gate, IPollingScheduleProvider schedule)
    : IRequestHandler<GetPipelineStatusQuery, PipelineStatus>
{
    public async Task<PipelineStatus> Handle(GetPipelineStatusQuery request, CancellationToken cancellationToken)
    {
        var snapshot = store.Snapshot();
        var effective = await schedule.GetAsync(cancellationToken);
        return new PipelineStatus(gate.IsRunning, snapshot.RunningSinceUtc, snapshot.LastPass, effective.Enabled, effective.PollIntervalMinutes);
    }
}
