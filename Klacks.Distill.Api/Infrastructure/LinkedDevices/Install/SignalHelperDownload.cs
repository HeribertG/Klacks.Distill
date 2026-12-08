// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices.Install;

/// <summary>
/// The result of one download.
/// </summary>
/// <param name="Kind">How it ended</param>
/// <param name="Sha256">The lower-case hex SHA-256 of what was read when <see cref="SignalHelperDownloadKind.Done"/>, otherwise null</param>
/// <param name="Bytes">What was read, for a download into memory only; otherwise null</param>
public sealed record SignalHelperDownload(SignalHelperDownloadKind Kind, string? Sha256, byte[]? Bytes = null)
{
    public static SignalHelperDownload Ended(SignalHelperDownloadKind kind) => new(kind, null);
}
