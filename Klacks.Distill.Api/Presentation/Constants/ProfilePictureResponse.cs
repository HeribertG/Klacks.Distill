// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Presentation.Constants;

/// <summary>
/// Headers of the profile picture answer: never kept by a shared or a browser cache (<see cref="CacheControl"/>, which the security
/// header middleware leaves as it is because it holds <c>no-store</c>), and shown in place, never offered as a download
/// (<see cref="ContentDisposition"/>). <see cref="ReadBufferBytes"/> is the size of one read of the upload.
/// </summary>
public static class ProfilePictureResponse
{
    public const string CacheControl = "private, no-store";
    public const string ContentDisposition = "inline";
    public const int ReadBufferBytes = 16 * 1024;
}
