// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Klacks.Distill.Tests.LinkedDevices;

/// <summary>
/// A write-only stream that keeps a reference to the array behind every buffer it was given (not a copy), so a test can look at what
/// the writer left in its own buffer after the write returned.
/// </summary>
internal sealed class CapturingWriteStream : Stream
{
    private readonly List<byte[]> _arrays = [];

    internal IReadOnlyList<byte[]> Arrays => _arrays;

    public override bool CanRead => false;

    public override bool CanSeek => false;

    public override bool CanWrite => true;

    public override long Length => throw new NotSupportedException();

    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

    public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
    {
        if (MemoryMarshal.TryGetArray(buffer, out var segment) && segment.Array is { } array)
        {
            _arrays.Add(array);
        }

        return ValueTask.CompletedTask;
    }

    public override void Write(byte[] buffer, int offset, int count) => _arrays.Add(buffer);

    public override Task FlushAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public override void Flush()
    {
    }

    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();
}
