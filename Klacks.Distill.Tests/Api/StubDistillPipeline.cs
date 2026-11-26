// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Tests.Api;

internal sealed class StubDistillPipeline : IDistillPipeline
{
    internal Exception? Failure { get; init; }

    internal PipelineRunResult Result { get; init; } = new(0, 0, 0, 0, 0, 0, 0);

    public Task<PipelineRunResult> RunOnceAsync(CancellationToken cancellationToken) =>
        Failure is null ? Task.FromResult(Result) : Task.FromException<PipelineRunResult>(Failure);
}
