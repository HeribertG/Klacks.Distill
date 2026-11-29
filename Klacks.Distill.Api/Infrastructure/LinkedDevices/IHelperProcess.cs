// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices;

/// <summary>
/// A running helper as the session sees it: its three pipes, whether it ended, and the two ways to stop it.
/// <see cref="SignalTerminate"/> asks politely (Unix: SIGTERM to its process group; Windows: nothing); disposing kills it with its
/// process tree if it still runs and releases everything (on Windows the Job Object closes and takes every process of it along).
/// </summary>
public interface IHelperProcess : IAsyncDisposable
{
    int ProcessId { get; }

    Stream StandardInput { get; }

    Stream StandardOutput { get; }

    Stream StandardError { get; }

    bool HasExited { get; }

    Task WaitForExitAsync(CancellationToken cancellationToken);

    void SignalTerminate();
}
