// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Presentation.Constants;

/// <summary>
/// Where the built web UI lives: <see cref="RootPathKey"/> (absolute, or relative to the content root), default <see cref="DefaultRootFolder"/>.
/// The index page and every file below <see cref="AssetsPath"/> (language files and other files whose name never changes between
/// builds) are sent with <see cref="IndexCacheControl"/>, so a browser asks again after an update instead of keeping an old UI or
/// old texts. The bundles carry a content hash in their name and need no such header.
/// </summary>
public static class UiHosting
{
    public const string RootPathKey = "Ui:RootPath";
    public const string DefaultRootFolder = "wwwroot";
    public const string IndexFile = "index.html";
    public const string IndexCacheControl = "no-cache";
    public const string AssetsPath = "/assets";
}
