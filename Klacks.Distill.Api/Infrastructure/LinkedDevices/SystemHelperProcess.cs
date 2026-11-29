// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices;

/// <summary>
/// A helper started by <see cref="HelperProcessLauncher"/>: the operating system process, and on Windows its Job Object. Disposing
/// kills the process tree if it still runs, then closes the job (which kills anything left in it) and the process handle; it never
/// throws for a process that already ended. <see cref="CloseJobObjectOnly"/> closes only the Job Object, as Windows does when
/// Distill dies; the process test uses it to prove kill-on-close.
/// </summary>
/// <param name="process">The started process with redirected pipes</param>
/// <param name="job">Its Job Object on Windows, otherwise null</param>
public sealed class SystemHelperProcess(Process process, IDisposable? job) : IHelperProcess
{
    private int _disposed;

    public int ProcessId => process.Id;

    public Stream StandardInput => process.StandardInput.BaseStream;

    public Stream StandardOutput => process.StandardOutput.BaseStream;

    public Stream StandardError => process.StandardError.BaseStream;

    public bool HasExited => process.HasExited;

    public Task WaitForExitAsync(CancellationToken cancellationToken) => process.WaitForExitAsync(cancellationToken);

    public void SignalTerminate()
    {
        if (!OperatingSystem.IsWindows() && !process.HasExited)
        {
            UnixSignals.Terminate(process.Id);
        }
    }

    internal void CloseJobObjectOnly() => job?.Dispose();

    public ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return ValueTask.CompletedTask;
        }

        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch (InvalidOperationException)
        {
        }
        finally
        {
            job?.Dispose();
            process.Dispose();
        }

        return ValueTask.CompletedTask;
    }
}
