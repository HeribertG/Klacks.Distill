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

    internal CancellationToken LastToken { get; private set; }

    internal TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    internal TaskCompletionSource? Release { get; init; }

    internal TimeSpan CancellationLinger { get; init; }

    public async Task<PipelineRunResult> RunOnceAsync(CancellationToken cancellationToken)
    {
        LastToken = cancellationToken;
        Interlocked.Increment(ref _runCount);
        Entered.TrySetResult();
        if (Release is not null)
        {
            await WaitForReleaseAsync(cancellationToken);
        }

        return Failure is null ? Result : throw Failure;
    }

    private async Task WaitForReleaseAsync(CancellationToken cancellationToken)
    {
        try
        {
            await Release!.Task.WaitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            await Task.Delay(CancellationLinger, CancellationToken.None);
            throw;
        }
    }
}
