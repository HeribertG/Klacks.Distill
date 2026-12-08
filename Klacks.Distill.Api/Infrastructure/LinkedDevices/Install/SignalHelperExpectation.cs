// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices.Install;

/// <summary>
/// The hashes a release's binary of this machine and its notices must have, taken from a verified source (the signed manifest, or for
/// the pinned tag the built-in pin).
/// </summary>
/// <param name="BinarySha256">SHA-256 of the binary, lower-case hex</param>
/// <param name="NoticesSha256">SHA-256 of <c>THIRD-PARTY-NOTICES.txt</c>, lower-case hex</param>
public sealed record SignalHelperExpectation(string BinarySha256, string NoticesSha256);
