// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// The one application-wide lock around "check that the mailbox is new, then store it". There is no unique index on host and user
/// name, so without this lock two creations of the same mailbox that arrive together can both pass the check and both be stored.
/// Password mailboxes and Microsoft mailboxes share it, because they count as the same mailbox for each other. Keep the work under
/// it short: no network call.
/// </summary>
public interface IMailboxCreationLock
{
    /// <summary>
    /// Waits without blocking a thread until no other caller holds the lock and returns a lease that releases it when disposed
    /// (disposing twice is harmless). A cancelled wait throws and leaves the lock untouched.
    /// </summary>
    Task<IDisposable> AcquireAsync(CancellationToken cancellationToken);
}
