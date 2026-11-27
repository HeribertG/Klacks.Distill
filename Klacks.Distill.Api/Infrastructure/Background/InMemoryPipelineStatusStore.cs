// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;

namespace Klacks.Distill.Api.Infrastructure.Background;

/// <summary>
/// Keeps the running pass and the last finished one in memory. Registered as a singleton; nothing survives a restart.
/// </summary>
public sealed class InMemoryPipelineStatusStore : IPipelineStatusStore
{
    private readonly Lock _gate = new();
    private DateTime? _runningSinceUtc;
    private PipelineLastPass? _lastPass;

    public void Begin(DateTime startedUtc)
    {
        lock (_gate)
        {
            _runningSinceUtc = startedUtc;
        }
    }

    public void End(PipelineLastPass pass)
    {
        lock (_gate)
        {
            _lastPass = pass;
            _runningSinceUtc = null;
        }
    }

    public PipelineStatusSnapshot Snapshot()
    {
        lock (_gate)
        {
            return new PipelineStatusSnapshot(_runningSinceUtc, _lastPass);
        }
    }
}
