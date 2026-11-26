// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Tests.Api;

internal sealed class StubDistillPipeline : IDistillPipeline
{
    private int _runCount;

    internal Exception? Failure { get; init; }

    internal PipelineRunResult Result { get; init; } = new(0, 0, 0, 0, 0, 0, 0, 0);

    internal int RunCount => _runCount;

    public Task<PipelineRunResult> RunOnceAsync(CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _runCount);
        return Failure is null ? Task.FromResult(Result) : Task.FromException<PipelineRunResult>(Failure);
    }
}
