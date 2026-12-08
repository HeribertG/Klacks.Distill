// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// What the install of the Signal helper ended with. Every outcome but <see cref="Installed"/> leaves nothing new behind.
/// </summary>
public enum SignalHelperInstallOutcome
{
    Installed = 0,
    AlreadyInstalled = 1,
    NotPublished = 2,
    DownloadFailed = 3,
    CheckFailed = 4,
    Unsupported = 5,
    CustomPath = 6,
    Busy = 7,
    WriteFailed = 8,
}
