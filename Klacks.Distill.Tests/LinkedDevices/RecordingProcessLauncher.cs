// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using Klacks.Distill.Api.Infrastructure.LinkedDevices;

namespace Klacks.Distill.Tests.LinkedDevices;

/// <summary>
/// Passes every start to a real launcher and records the process id of each started helper, so a test can prove afterwards that no
/// child process it caused is still running (<see cref="AnyAlive"/>).
/// </summary>
/// <param name="inner">The launcher that really starts the process</param>
internal sealed class RecordingProcessLauncher(IHelperProcessLauncher inner) : IHelperProcessLauncher
{
    private readonly Lock _gate = new();
    private readonly List<int> _processIds = [];

    internal IReadOnlyList<int> ProcessIds
    {
        get
        {
            lock (_gate)
            {
                return [.. _processIds];
            }
        }
    }

    internal bool AnyAlive => ProcessIds.Any(IsAlive);

    public IHelperProcess Start(HelperLaunchRequest request)
    {
        var process = inner.Start(request);
        lock (_gate)
        {
            _processIds.Add(process.ProcessId);
        }

        return process;
    }

    private static bool IsAlive(int processId)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            return !process.HasExited;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
