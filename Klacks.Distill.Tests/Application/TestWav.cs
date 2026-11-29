// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// Builds WAV bytes for tests: a RIFF/WAVE header, optional chunks in front of the <c>fmt </c> chunk, the <c>fmt </c> chunk with the
/// given format, channels and bits, and a <c>data</c> chunk of zero bytes. The first bytes of the data chunk can carry a marker.
/// </summary>
internal static class TestWav
{
    internal const int DefaultDataBytes = 3200;
    internal const int PcmFormat = 1;
    internal const int FloatFormat = 3;
    internal const int ExtensibleFormat = 0xFFFE;
    internal const int DefaultSampleRate = 16000;
    internal const int PlainFmtBytes = 16;

    internal static byte[] Pcm16Mono(int dataBytes = DefaultDataBytes, string? marker = null) =>
        Build(PcmFormat, 1, DefaultSampleRate, 16, dataBytes, marker);

    internal static byte[] Build(
        int format, int channels, int sampleRate, int bits, int dataBytes = DefaultDataBytes, string? marker = null,
        byte[]? chunksBeforeFmt = null, int fmtBytes = PlainFmtBytes)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream, Encoding.ASCII);
        var blockAlign = channels * bits / 8;
        writer.Write(Encoding.ASCII.GetBytes("RIFF"));
        writer.Write(0);
        writer.Write(Encoding.ASCII.GetBytes("WAVE"));
        if (chunksBeforeFmt is not null)
        {
            writer.Write(chunksBeforeFmt);
        }

        writer.Write(Encoding.ASCII.GetBytes("fmt "));
        writer.Write(fmtBytes);
        writer.Write((ushort)format);
        writer.Write((ushort)channels);
        writer.Write(sampleRate);
        writer.Write(sampleRate * blockAlign);
        writer.Write((ushort)blockAlign);
        writer.Write((ushort)bits);
        writer.Write(new byte[Math.Max(0, fmtBytes - PlainFmtBytes)]);
        writer.Write(Encoding.ASCII.GetBytes("data"));
        writer.Write(dataBytes);
        var data = new byte[dataBytes];
        if (marker is not null)
        {
            Encoding.ASCII.GetBytes(marker).CopyTo(data, 0);
        }

        writer.Write(data);
        writer.Flush();
        var bytes = stream.ToArray();
        BitConverter.GetBytes(bytes.Length - 8).CopyTo(bytes, 4);
        return bytes;
    }

    internal static byte[] Chunk(string id, int size, bool padded = false)
    {
        var body = new byte[size + (padded ? 1 : 0)];
        return [.. Encoding.ASCII.GetBytes(id), .. BitConverter.GetBytes(size), .. body];
    }
}
