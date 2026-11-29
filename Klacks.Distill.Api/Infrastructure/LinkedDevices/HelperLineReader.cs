// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Text;

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices;

/// <summary>
/// Reads the helper's stdout one line at a time (contract section 1): at most <see cref="HelperContract.MaxLineBytes"/> bytes per line
/// including its line feed. It never holds more than one line plus one read chunk in memory: a line that grows past the limit is
/// reported as <see cref="HelperLineReadKind.TooLong"/> at once (the caller ends the helper). A line not ended by a line feed when the
/// stream ends is discarded. Bytes that are not UTF-8 are refused. Not thread-safe: one reader task per helper.
/// </summary>
/// <param name="stream">The helper's stdout</param>
public sealed class HelperLineReader(Stream stream)
{
    private const int ReadChunkBytes = 4096;
    private const byte LineFeed = (byte)HelperContract.LineEnd;

    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    private readonly byte[] _chunk = new byte[ReadChunkBytes];
    private int _start;
    private int _end;

    public async Task<HelperLineRead> ReadLineAsync(CancellationToken cancellationToken)
    {
        var line = new ArrayBufferWriter<byte>();
        while (true)
        {
            if (_start == _end)
            {
                _start = 0;
                _end = await stream.ReadAsync(_chunk, cancellationToken);
                if (_end == 0)
                {
                    return HelperLineRead.EndOfStream;
                }
            }

            var available = _chunk.AsSpan(_start, _end - _start);
            var lineFeed = available.IndexOf(LineFeed);
            var take = lineFeed < 0 ? available.Length : lineFeed;
            if (line.WrittenCount + take > HelperContract.MaxLineBytes - 1)
            {
                _start = _end;
                return HelperLineRead.TooLong;
            }

            line.Write(available[..take]);
            _start += lineFeed < 0 ? take : take + 1;
            if (lineFeed >= 0)
            {
                return Decode(line.WrittenSpan);
            }
        }
    }

    private static HelperLineRead Decode(ReadOnlySpan<byte> bytes)
    {
        try
        {
            return HelperLineRead.Of(StrictUtf8.GetString(bytes));
        }
        catch (DecoderFallbackException)
        {
            return HelperLineRead.NotUtf8;
        }
    }
}
