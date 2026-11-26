// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Tests.Api;

internal sealed class StubDistillPipeline : IDistillPipeline
{
    private int _runCount;

    internal Exception? Failure { get; init; }

    internal PipelineRunResult Result { get; init; } = new(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);

    internal int RunCount => _runCount;

    internal TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    internal TaskCompletionSource? Release { get; init; }

    public async Task<PipelineRunResult> RunOnceAsync(CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _runCount);
        Entered.TrySetResult();
        if (Release is not null)
        {
            await Release.Task;
        }

        return Failure is null ? Result : throw Failure;
    }
}
