// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Slack;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// Never waits; records every turn (Slack method) and every requested delay, so tests run at full speed and can still check the
/// pacing calls.
/// </summary>
internal sealed class ImmediateSlackRequestPacer : ISlackRequestPacer
{
    private readonly Lock _gate = new();

    internal List<string> Turns { get; } = [];

    internal List<TimeSpan> Delays { get; } = [];

    public Task WaitTurnAsync(Guid accountId, string method, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            Turns.Add(method);
        }

        return Task.CompletedTask;
    }

    public Task DelayAsync(TimeSpan delay, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            Delays.Add(delay);
        }

        return Task.CompletedTask;
    }
}
