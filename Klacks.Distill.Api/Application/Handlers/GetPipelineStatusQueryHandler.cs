// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Builds the pipeline status: the running flag comes from the run gate, so it means exactly that a start would be refused now.
/// </summary>
/// <param name="store">The running and the last pass</param>
/// <param name="gate">Held while any pass runs, whoever started it</param>
/// <param name="options">Polling switch and interval</param>
public sealed class GetPipelineStatusQueryHandler(IPipelineStatusStore store, IPipelineRunGate gate, IOptions<DistillOptions> options)
    : IRequestHandler<GetPipelineStatusQuery, PipelineStatus>
{
    public Task<PipelineStatus> Handle(GetPipelineStatusQuery request, CancellationToken cancellationToken)
    {
        var snapshot = store.Snapshot();
        return Task.FromResult(new PipelineStatus(
            gate.IsRunning,
            snapshot.RunningSinceUtc,
            snapshot.LastPass,
            options.Value.PollingEnabled,
            Math.Max(DistillOptions.MinPollIntervalMinutes, options.Value.PollIntervalMinutes)));
    }
}
