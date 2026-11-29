// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// One process-wide lock per linked-device account (design D5, the counterpart of the Telegram session lock): the intake holds it
/// while it stores one line, delete and re-link hold it while they end and replace the device, so an account is never removed while
/// one of its messages is being stored. The connection test does not take it.
/// </summary>
public interface ILinkedDeviceLock
{
    /// <summary>
    /// Waits without blocking a thread until no other caller holds the account's lock; the lease releases it when disposed.
    /// </summary>
    Task<IDisposable> AcquireAsync(Guid accountId, CancellationToken cancellationToken);

    /// <summary>
    /// Like <see cref="AcquireAsync"/>, but gives up after <paramref name="wait"/> (measured on the injected time provider).
    /// </summary>
    /// <returns>The lease, or null when the wait ran out; a cancelled token throws and holds nothing</returns>
    Task<IDisposable?> TryAcquireAsync(Guid accountId, TimeSpan wait, CancellationToken cancellationToken);
}
