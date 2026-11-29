// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Tests.LinkedDevices;

/// <summary>
/// A read-only stream over fixed bytes that hands out at most <paramref name="chunkBytes"/> per read and counts what it handed out,
/// so a test sees how much a reader consumed. Optionally endless: after the bytes it repeats <paramref name="filler"/> for ever.
/// </summary>
/// <param name="bytes">The bytes to hand out</param>
/// <param name="chunkBytes">At most this many bytes per read</param>
/// <param name="filler">When set, handed out for ever after the bytes</param>
internal sealed class TrickleStream(byte[] bytes, int chunkBytes, byte? filler = null) : Stream
{
    private int _position;

    internal long BytesHandedOut { get; private set; }

    public override bool CanRead => true;

    public override bool CanSeek => false;

    public override bool CanWrite => false;

    public override long Length => throw new NotSupportedException();

    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

    public override int Read(byte[] buffer, int offset, int count)
    {
        var take = Math.Min(Math.Min(count, chunkBytes), filler is null ? bytes.Length - _position : int.MaxValue);
        for (var index = 0; index < take; index++)
        {
            buffer[offset + index] = _position < bytes.Length ? bytes[_position] : filler!.Value;
            _position++;
        }

        BytesHandedOut += take;
        return take;
    }

    public override void Flush()
    {
    }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}
