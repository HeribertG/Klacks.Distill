// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Background;

namespace Klacks.Distill.Tests.Api;

internal sealed class CountingPipelineStatusStore : IPipelineStatusStore
{
    private readonly InMemoryPipelineStatusStore _inner = new();
    private int _endCount;

    internal int EndCount => Volatile.Read(ref _endCount);

    public void Begin(DateTime startedUtc) => _inner.Begin(startedUtc);

    public void End(PipelineLastPass pass)
    {
        Interlocked.Increment(ref _endCount);
        _inner.End(pass);
    }

    public PipelineStatusSnapshot Snapshot() => _inner.Snapshot();
}
