// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The profile picture check accepts JPEG bytes by their start and end markers and their size only; everything else is refused.
/// </summary>
[TestFixture]
public class ProfilePictureContentTests
{
    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly byte[] GifSignature = Encoding.ASCII.GetBytes("GIF89a");

    [Test]
    public void A_jpeg_of_the_smallest_size_is_accepted() =>
        ProfilePictureContent.IsAcceptable(Jpeg(ProfilePictureRules.MinBytes)).ShouldBeTrue();

    [Test]
    public void A_jpeg_of_the_largest_size_is_accepted() =>
        ProfilePictureContent.IsAcceptable(Jpeg(ProfilePictureRules.MaxBytes)).ShouldBeTrue();

    [Test]
    public void A_jpeg_one_byte_too_short_is_refused() =>
        ProfilePictureContent.IsAcceptable(Jpeg(ProfilePictureRules.MinBytes - 1)).ShouldBeFalse();

    [Test]
    public void A_jpeg_one_byte_too_long_is_refused() =>
        ProfilePictureContent.IsAcceptable(Jpeg(ProfilePictureRules.MaxBytes + 1)).ShouldBeFalse();

    [Test]
    public void A_jpeg_without_its_end_marker_is_refused()
    {
        var bytes = Jpeg(ProfilePictureRules.MinBytes);
        bytes[^1] = 0x00;

        ProfilePictureContent.IsAcceptable(bytes).ShouldBeFalse();
    }

    [TestCase(0)]
    [TestCase(1)]
    [TestCase(2)]
    public void A_jpeg_with_a_broken_start_marker_is_refused(int index)
    {
        var bytes = Jpeg(ProfilePictureRules.MinBytes);
        bytes[index] = 0x00;

        ProfilePictureContent.IsAcceptable(bytes).ShouldBeFalse();
    }

    [Test]
    public void A_png_is_refused() => ProfilePictureContent.IsAcceptable(WithEnd(PngSignature)).ShouldBeFalse();

    [Test]
    public void A_gif_is_refused() => ProfilePictureContent.IsAcceptable(WithEnd(GifSignature)).ShouldBeFalse();

    [Test]
    public void Plain_text_is_refused() =>
        ProfilePictureContent.IsAcceptable(Encoding.UTF8.GetBytes(new string('x', ProfilePictureRules.MinBytes))).ShouldBeFalse();

    [Test]
    public void Nothing_is_refused() => ProfilePictureContent.IsAcceptable([]).ShouldBeFalse();

    internal static byte[] Jpeg(int length)
    {
        var bytes = new byte[length];
        ProfilePictureRules.StartMarker.CopyTo(bytes);
        ProfilePictureRules.EndMarker.CopyTo(bytes.AsSpan(length - ProfilePictureRules.EndMarker.Length));
        return bytes;
    }

    private static byte[] WithEnd(byte[] signature)
    {
        var bytes = new byte[ProfilePictureRules.MinBytes];
        signature.CopyTo(bytes, 0);
        ProfilePictureRules.EndMarker.CopyTo(bytes.AsSpan(bytes.Length - ProfilePictureRules.EndMarker.Length));
        return bytes;
    }
}
