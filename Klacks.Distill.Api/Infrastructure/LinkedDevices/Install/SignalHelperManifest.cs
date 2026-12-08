// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices.Install;

/// <summary>
/// The signed description of one Signal helper release (<c>manifest.json</c>, signed in <c>manifest.json.sig</c>).
/// </summary>
/// <param name="Tag">The release tag the manifest was signed for</param>
/// <param name="Assets">Per binary file name its SHA-256, lower-case hex</param>
/// <param name="NoticesSha256">SHA-256 of <c>THIRD-PARTY-NOTICES.txt</c>, lower-case hex</param>
public sealed record SignalHelperManifest(string Tag, IReadOnlyDictionary<string, string> Assets, string NoticesSha256);
