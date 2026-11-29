// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Mime;

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// What Distill accepts as the owner's profile picture: a JPEG of <see cref="MinBytes"/> to <see cref="MaxBytes"/> bytes that starts
/// with <see cref="StartMarker"/> (start of image and the first marker) and ends with <see cref="EndMarker"/> (end of image). The
/// bytes are only checked, never decoded. <see cref="MediaType"/> is the one content type of the upload and of the answer.
/// </summary>
public static class ProfilePictureRules
{
    public const int MinBytes = 100;
    public const int MaxBytes = 256 * 1024;
    public const string MediaType = MediaTypeNames.Image.Jpeg;

    public static ReadOnlySpan<byte> StartMarker => [0xFF, 0xD8, 0xFF];

    public static ReadOnlySpan<byte> EndMarker => [0xFF, 0xD9];
}
