// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Tests.LinkedDevices;

/// <summary>
/// A write-only stream that forwards to an inner stream until <see cref="Break"/> is called; from then on every write throws
/// <see cref="IOException"/>, like the stdin of a process that died. <see cref="DelayAfterFlush"/> holds every flush back for a real
/// moment after the bytes reached the inner stream, like a slow pipe, so the reader on the other side can act before the writer returns.
/// With <see cref="Stuck"/> every write waits, ignoring its token, until <see cref="Break"/> (a helper that stopped reading its stdin,
/// whose pipe is full); <see cref="StuckEntered"/> says a write began waiting.
/// </summary>
/// <param name="inner">The stream that receives the writes</param>
internal sealed class BreakableStream(Stream inner) : Stream
{
    private readonly TaskCompletionSource _released = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private volatile bool _broken;

    public override bool CanRead => false;

    public override bool CanSeek => false;

    public override bool CanWrite => true;

    public override long Length => throw new NotSupportedException();

    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

    internal TimeSpan DelayAfterFlush { get; set; } = TimeSpan.Zero;

    internal volatile bool Stuck;

    internal TaskCompletionSource StuckEntered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    internal void Break()
    {
        _broken = true;
        _released.TrySetResult();
    }

    public override void Write(byte[] buffer, int offset, int count)
    {
        ThrowIfBroken();
        inner.Write(buffer, offset, count);
    }

    public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
    {
        ThrowIfBroken();
        if (Stuck)
        {
            StuckEntered.TrySetResult();
            await _released.Task;
            ThrowIfBroken();
        }

        await inner.WriteAsync(buffer, cancellationToken);
    }

    public override async Task FlushAsync(CancellationToken cancellationToken)
    {
        ThrowIfBroken();
        await inner.FlushAsync(cancellationToken);
        if (DelayAfterFlush > TimeSpan.Zero)
        {
            await Task.Delay(DelayAfterFlush, CancellationToken.None);
        }
    }

    public override void Flush() => ThrowIfBroken();

    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Close()
    {
        inner.Close();
        base.Close();
    }

    private void ThrowIfBroken()
    {
        if (_broken)
        {
            throw new IOException("The fake helper's stdin is broken.");
        }
    }
}
