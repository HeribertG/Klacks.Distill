// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// In-memory record of Telegram flood waits per account (design 3.6): while a wait is not over, the account is not read. Lost on
/// restart; the next call then meets the wait again.
/// </summary>
public interface ITelegramFloodGate
{
    /// <returns>The end of the wait when it is still running, else null</returns>
    DateTime? ClosedUntil(Guid accountId, DateTime nowUtc);

    void Close(Guid accountId, DateTime untilUtc);
}
