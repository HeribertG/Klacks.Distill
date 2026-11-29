// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// Whether removing an account ended its session (Telegram) or its linked device (WhatsApp, Signal) at the source: not needed (none of
/// these kinds), done (confirmed), or failed (offline, timed out, already ended, no helper, or no readable stored session).
/// </summary>
public enum RemoteLogoutResult
{
    NotNeeded = 0,
    Done = 1,
    Failed = 2,
}
