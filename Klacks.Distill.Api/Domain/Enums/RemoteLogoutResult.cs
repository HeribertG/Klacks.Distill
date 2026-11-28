// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// Whether removing an account ended its session at the source: not needed (not a Telegram account), done, or failed (offline, timed
/// out, already ended, or no readable stored session).
/// </summary>
public enum RemoteLogoutResult
{
    NotNeeded = 0,
    Done = 1,
    Failed = 2,
}
