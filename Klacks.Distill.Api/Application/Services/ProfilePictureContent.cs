// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Checks an uploaded profile picture against <see cref="ProfilePictureRules"/> by its size and its JPEG start and end markers only;
/// the image is never decoded.
/// </summary>
public static class ProfilePictureContent
{
    /// <param name="content">The uploaded bytes</param>
    public static bool IsAcceptable(ReadOnlySpan<byte> content) =>
        content.Length >= ProfilePictureRules.MinBytes
        && content.Length <= ProfilePictureRules.MaxBytes
        && content.StartsWith(ProfilePictureRules.StartMarker)
        && content.EndsWith(ProfilePictureRules.EndMarker);
}
