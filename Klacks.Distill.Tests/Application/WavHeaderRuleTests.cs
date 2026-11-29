// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Application.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The WAV check accepts only a RIFF/WAVE file whose <c>fmt </c> chunk (found by walking the chunks, not at a fixed place) says PCM,
/// one channel and 16 bits, and refuses everything else, also a header that is cut short or names an absurd chunk size.
/// </summary>
[TestFixture]
public class WavHeaderRuleTests
{
    private const int FloatBits = 32;
    private const int EightBits = 8;
    private const int StereoChannels = 2;
    private const int ExtensibleFmtBytes = 40;
    private const int CutFmtBytes = 14;
    private const int OddChunkBytes = 5;
    private const int EvenChunkBytes = 12;
    private const int RiffHeaderBytes = 12;
    private const int ChunkHeaderBytes = 8;
    private const int CutInsideFmtBytes = RiffHeaderBytes + ChunkHeaderBytes + 10;

    [Test]
    public void Plain_pcm_mono_16_bit_is_accepted() =>
        WavHeaderRule.IsPcmMono16Bit(TestWav.Pcm16Mono()).ShouldBeTrue();

    [Test]
    public void A_header_without_any_audio_data_is_still_accepted_because_only_the_header_is_checked() =>
        WavHeaderRule.IsPcmMono16Bit(TestWav.Pcm16Mono(dataBytes: 0)).ShouldBeTrue();

    [Test]
    public void A_fmt_chunk_with_the_extra_size_field_is_accepted() =>
        WavHeaderRule.IsPcmMono16Bit(TestWav.Build(TestWav.PcmFormat, 1, TestWav.DefaultSampleRate, 16, fmtBytes: 18)).ShouldBeTrue();

    [TestCase(EvenChunkBytes)]
    [TestCase(OddChunkBytes)]
    public void Chunks_in_front_of_the_fmt_chunk_are_skipped_and_an_odd_one_counts_its_pad_byte(int listBytes)
    {
        var wav = TestWav.Build(
            TestWav.PcmFormat, 1, TestWav.DefaultSampleRate, 16, chunksBeforeFmt: TestWav.Chunk("LIST", listBytes, padded: listBytes % 2 == 1));

        WavHeaderRule.IsPcmMono16Bit(wav).ShouldBeTrue();
    }

    [TestCase(TestWav.PcmFormat, StereoChannels, 16, TestName = "stereo")]
    [TestCase(TestWav.PcmFormat, 1, EightBits, TestName = "8 bit")]
    [TestCase(TestWav.PcmFormat, 1, 24, TestName = "24 bit")]
    [TestCase(TestWav.PcmFormat, 0, 16, TestName = "no channel")]
    [TestCase(TestWav.FloatFormat, 1, FloatBits, TestName = "32 bit float")]
    [TestCase(TestWav.FloatFormat, 1, 16, TestName = "float format with 16 bits")]
    [TestCase(6, 1, EightBits, TestName = "a-law")]
    [TestCase(TestWav.ExtensibleFormat, 1, 16, TestName = "extensible format")]
    [TestCase(0, 1, 16, TestName = "format 0")]
    public void Anything_but_pcm_mono_16_bit_is_refused(int format, int channels, int bits) =>
        WavHeaderRule.IsPcmMono16Bit(TestWav.Build(format, channels, TestWav.DefaultSampleRate, bits)).ShouldBeFalse();

    [Test]
    public void An_extensible_fmt_chunk_is_refused_even_when_it_says_pcm_mono_16_bit_inside() =>
        WavHeaderRule.IsPcmMono16Bit(
            TestWav.Build(TestWav.ExtensibleFormat, 1, TestWav.DefaultSampleRate, 16, fmtBytes: ExtensibleFmtBytes)).ShouldBeFalse();

    [TestCase("RIFX")]
    [TestCase("RF64")]
    [TestCase("riff")]
    public void A_file_that_does_not_start_with_riff_is_refused(string start)
    {
        var wav = TestWav.Pcm16Mono();
        Encoding.ASCII.GetBytes(start).CopyTo(wav, 0);

        WavHeaderRule.IsPcmMono16Bit(wav).ShouldBeFalse();
    }

    [Test]
    public void A_riff_file_that_is_not_wave_is_refused()
    {
        var wav = TestWav.Pcm16Mono();
        Encoding.ASCII.GetBytes("AVI ").CopyTo(wav, 8);

        WavHeaderRule.IsPcmMono16Bit(wav).ShouldBeFalse();
    }

    [Test]
    public void Nothing_is_refused() => WavHeaderRule.IsPcmMono16Bit([]).ShouldBeFalse();

    [TestCase(1)]
    [TestCase(RiffHeaderBytes - 1)]
    [TestCase(RiffHeaderBytes)]
    [TestCase(RiffHeaderBytes + ChunkHeaderBytes - 1)]
    [TestCase(CutInsideFmtBytes)]
    public void A_header_that_is_cut_short_is_refused(int length) =>
        WavHeaderRule.IsPcmMono16Bit(TestWav.Pcm16Mono()[..length]).ShouldBeFalse();

    [Test]
    public void A_fmt_chunk_that_says_it_is_shorter_than_the_pcm_fields_is_refused() =>
        WavHeaderRule.IsPcmMono16Bit(TestWav.Build(TestWav.PcmFormat, 1, TestWav.DefaultSampleRate, 16, fmtBytes: CutFmtBytes)).ShouldBeFalse();

    [Test]
    public void A_file_without_a_fmt_chunk_is_refused()
    {
        byte[] wav = [.. Encoding.ASCII.GetBytes("RIFF"), 0, 0, 0, 0, .. Encoding.ASCII.GetBytes("WAVE"), .. TestWav.Chunk("data", 100)];

        WavHeaderRule.IsPcmMono16Bit(wav).ShouldBeFalse();
    }

    [TestCase(0xFFFFFFFFu)]
    [TestCase(0x80000000u)]
    [TestCase(0x7FFFFFF0u)]
    public void A_chunk_in_front_of_the_fmt_chunk_with_an_absurd_size_is_refused_without_a_failure(uint size)
    {
        byte[] huge = [.. Encoding.ASCII.GetBytes("JUNK"), .. BitConverter.GetBytes(size)];
        var wav = TestWav.Build(TestWav.PcmFormat, 1, TestWav.DefaultSampleRate, 16, chunksBeforeFmt: huge);

        WavHeaderRule.IsPcmMono16Bit(wav).ShouldBeFalse();
    }

    [Test]
    public void A_chunk_whose_size_ends_exactly_at_the_end_of_the_file_without_a_fmt_chunk_is_refused()
    {
        byte[] wav = [.. Encoding.ASCII.GetBytes("RIFF"), 0, 0, 0, 0, .. Encoding.ASCII.GetBytes("WAVE"), .. TestWav.Chunk("JUNK", EvenChunkBytes)];

        WavHeaderRule.IsPcmMono16Bit(wav).ShouldBeFalse();
    }
}
