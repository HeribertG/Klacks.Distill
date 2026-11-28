// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// One process-wide lock per Telegram account, held by the pass, the connection test and the removal, so one session is never used
/// by two connections at once (Telegram invalidates such a session with <c>AUTH_KEY_DUPLICATED</c>).
/// </summary>
public interface ITelegramSessionLock
{
    /// <summary>
    /// Waits without blocking a thread until no other caller holds the account's lock; the lease releases it when disposed.
    /// </summary>
    Task<IDisposable> AcquireAsync(Guid accountId, CancellationToken cancellationToken);
}
