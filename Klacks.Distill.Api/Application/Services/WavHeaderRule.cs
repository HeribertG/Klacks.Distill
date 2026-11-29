// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using System.Text;
using Klacks.Distill.Api.Application.Constants;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Checks the header of the audio the web UI sends for speech input: it must be a RIFF/WAVE file whose <c>fmt </c> chunk says
/// PCM (<see cref="SpeechRules.WavFormatPcm"/>), <see cref="SpeechRules.WavChannels"/> channel and
/// <see cref="SpeechRules.WavBitsPerSample"/> bits. The chunks after the 12-byte header are walked with bounds checks (an odd chunk is
/// padded to an even size), so the <c>fmt </c> chunk may follow other chunks; the extensible format is refused. Only the header is
/// read; the samples are never looked at.
/// </summary>
public static class WavHeaderRule
{
    private const int RiffHeaderBytes = 12;
    private const int ChunkHeaderBytes = 8;
    private const int IdBytes = 4;
    private const int ChunkSizeOffset = 4;
    private const int WaveIdOffset = 8;
    private const int FmtFieldsBytes = 16;
    private const int ChannelsOffset = 2;
    private const int BitsPerSampleOffset = 14;
    private const int PadMask = 1;
    private const string RiffId = "RIFF";
    private const string WaveId = "WAVE";
    private const string FmtId = "fmt ";

    private static readonly byte[] Riff = Encoding.ASCII.GetBytes(RiffId);
    private static readonly byte[] Wave = Encoding.ASCII.GetBytes(WaveId);
    private static readonly byte[] Fmt = Encoding.ASCII.GetBytes(FmtId);

    /// <param name="wav">The bytes of the body</param>
    public static bool IsPcmMono16Bit(ReadOnlySpan<byte> wav)
    {
        if (wav.Length < RiffHeaderBytes
            || !wav[..IdBytes].SequenceEqual(Riff)
            || !wav.Slice(WaveIdOffset, IdBytes).SequenceEqual(Wave))
        {
            return false;
        }

        var offset = (long)RiffHeaderBytes;
        while (offset + ChunkHeaderBytes <= wav.Length)
        {
            var start = (int)offset;
            var size = BinaryPrimitives.ReadUInt32LittleEndian(wav[(start + ChunkSizeOffset)..]);
            var body = start + ChunkHeaderBytes;
            if (wav.Slice(start, IdBytes).SequenceEqual(Fmt))
            {
                return size >= FmtFieldsBytes && body + FmtFieldsBytes <= wav.Length && FieldsSayPcmMono16Bit(wav.Slice(body, FmtFieldsBytes));
            }

            offset = body + (long)size + (size & PadMask);
        }

        return false;
    }

    private static bool FieldsSayPcmMono16Bit(ReadOnlySpan<byte> fmtFields) =>
        BinaryPrimitives.ReadUInt16LittleEndian(fmtFields) == SpeechRules.WavFormatPcm
        && BinaryPrimitives.ReadUInt16LittleEndian(fmtFields[ChannelsOffset..]) == SpeechRules.WavChannels
        && BinaryPrimitives.ReadUInt16LittleEndian(fmtFields[BitsPerSampleOffset..]) == SpeechRules.WavBitsPerSample;
}
