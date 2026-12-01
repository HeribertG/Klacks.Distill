// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// A readable stream of a given length that holds the JSON array <c>[ ... ]</c> padded with spaces, produced on the fly so that a test
/// can send several megabytes without holding them.
/// </summary>
/// <param name="length">The number of bytes the stream gives before it ends</param>
internal sealed class GeneratedStream(long length) : Stream
{
    private const byte Open = (byte)'[';
    private const byte Close = (byte)']';
    private const byte Pad = (byte)' ';

    private long _position;

    public override bool CanRead => true;

    public override bool CanSeek => false;

    public override bool CanWrite => false;

    public override long Length => length;

    public override long Position
    {
        get => _position;
        set => throw new NotSupportedException();
    }

    public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

    public override int Read(Span<byte> buffer)
    {
        var count = (int)Math.Min(buffer.Length, length - _position);
        for (var index = 0; index < count; index++)
        {
            var at = _position + index;
            buffer[index] = at == 0 ? Open : at == length - 1 ? Close : Pad;
        }

        _position += count;
        return count;
    }

    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
        ValueTask.FromResult(Read(buffer.Span));

    public override void Flush()
    {
    }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}
