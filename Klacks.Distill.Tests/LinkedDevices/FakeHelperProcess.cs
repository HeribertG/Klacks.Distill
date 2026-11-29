// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.IO.Pipelines;
using Klacks.Distill.Api.Infrastructure.LinkedDevices;

namespace Klacks.Distill.Tests.LinkedDevices;

/// <summary>
/// The process side of an in-process <see cref="FakeHelper"/>: three in-memory pipes and an exit flag. Records whether Distill asked
/// it to terminate and whether it was disposed (killed).
/// </summary>
internal sealed class FakeHelperProcess : IHelperProcess
{
    private static int _nextId = 70000;

    private readonly TaskCompletionSource _exited = new(TaskCreationOptions.RunContinuationsAsynchronously);

    internal FakeHelperProcess()
    {
        StdinPipe = new Pipe();
        StdoutPipe = new Pipe();
        StderrPipe = new Pipe();
        BreakableStdin = new BreakableStream(StdinPipe.Writer.AsStream());
        ProcessId = Interlocked.Increment(ref _nextId);
    }

    internal Pipe StdinPipe { get; }

    internal Pipe StdoutPipe { get; }

    internal Pipe StderrPipe { get; }

    internal BreakableStream BreakableStdin { get; }

    internal bool TerminateSignalled { get; private set; }

    internal bool Disposed { get; private set; }

    public int ProcessId { get; }

    public Stream StandardInput => BreakableStdin;

    public Stream StandardOutput => StdoutPipe.Reader.AsStream();

    public Stream StandardError => StderrPipe.Reader.AsStream();

    public bool HasExited => _exited.Task.IsCompleted;

    public Task WaitForExitAsync(CancellationToken cancellationToken) => _exited.Task.WaitAsync(cancellationToken);

    public void SignalTerminate() => TerminateSignalled = true;

    internal void MarkExited()
    {
        BreakableStdin.Break();
        StdoutPipe.Writer.Complete();
        StderrPipe.Writer.Complete();
        _exited.TrySetResult();
    }

    public ValueTask DisposeAsync()
    {
        Disposed = true;
        MarkExited();
        return ValueTask.CompletedTask;
    }
}
