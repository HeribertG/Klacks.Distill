// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices.Install;

/// <summary>
/// How one download of a release file ended: done, not there (404, also for a release that is still a draft), refused because a
/// redirect left HTTPS or the allowed hosts, larger than its limit, or failed otherwise (network, timeout, another status).
/// </summary>
public enum SignalHelperDownloadKind
{
    Done = 0,
    NotFound = 1,
    ForeignHost = 2,
    TooLarge = 3,
    Failed = 4,
}
