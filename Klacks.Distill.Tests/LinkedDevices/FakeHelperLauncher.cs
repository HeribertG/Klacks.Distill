// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.LinkedDevices;

namespace Klacks.Distill.Tests.LinkedDevices;

/// <summary>
/// A launcher that starts in-process <see cref="FakeHelper"/>s. Every start is recorded with its request; <see cref="Create"/>
/// shapes each new fake before Distill talks to it (its hello, its responder); <see cref="OnStart"/> runs at the moment of the start
/// (to look at the binary while Distill starts it).
/// </summary>
internal sealed class FakeHelperLauncher : IHelperProcessLauncher
{
    private readonly Lock _gate = new();
    private readonly List<(HelperLaunchRequest Request, FakeHelper Helper)> _started = [];

    internal Func<int, FakeHelper> Create { get; set; } = _ => new FakeHelper();

    internal Action<HelperLaunchRequest>? OnStart { get; set; }

    internal IReadOnlyList<(HelperLaunchRequest Request, FakeHelper Helper)> Started
    {
        get
        {
            lock (_gate)
            {
                return [.. _started];
            }
        }
    }

    internal FakeHelper Last => Started[^1].Helper;

    public IHelperProcess Start(HelperLaunchRequest request)
    {
        OnStart?.Invoke(request);
        FakeHelper helper;
        lock (_gate)
        {
            helper = Create(_started.Count);
            _started.Add((request, helper));
        }

        return helper.Process;
    }
}
