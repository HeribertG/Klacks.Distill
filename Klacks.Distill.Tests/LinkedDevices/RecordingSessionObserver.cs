// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.LinkedDevices;

namespace Klacks.Distill.Tests.LinkedDevices;

/// <summary>
/// Records every event a session raised, in order. A state fails with <see cref="StateFailure"/> when one is set (after it was
/// recorded), like a database write of the supervisor that failed.
/// </summary>
internal sealed class RecordingSessionObserver : IHelperSessionObserver
{
    private readonly Lock _gate = new();
    private readonly List<object> _events = [];

    internal Exception? StateFailure { get; set; }

    internal IReadOnlyList<object> Events
    {
        get
        {
            lock (_gate)
            {
                return [.. _events];
            }
        }
    }

    public Task OnStateAsync(HelperStateReport report)
    {
        Record(report);
        return StateFailure is { } failure ? Task.FromException(failure) : Task.CompletedTask;
    }

    public Task OnLinkStepAsync(HelperLinkStep step) => Record(step);

    public Task OnLinkedAsync(LinkedDeviceSelf self) => Record(self);

    public Task OnLinkFailedAsync(string reason) => Record(reason);

    public Task OnEndedAsync(HelperSessionEnd end) => Record(end);

    private Task Record(object item)
    {
        lock (_gate)
        {
            _events.Add(item);
        }

        return Task.CompletedTask;
    }
}
