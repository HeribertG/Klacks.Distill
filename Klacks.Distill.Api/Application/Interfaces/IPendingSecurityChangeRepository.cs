// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// The protected changes announced from restricted sessions (<c>pending_security_change</c>), at most one open row per kind and target.
/// </summary>
public interface IPendingSecurityChangeRepository
{
    /// <summary>
    /// Announces a change unless one of the same kind and target is still open; a row past its validity is replaced. Runs under the lock
    /// of the owner row, so two requests announce once, and writes nothing when the asking session is no longer active (a cancel that
    /// committed while the request was on its way revoked it).
    /// </summary>
    /// <param name="kind">What is announced</param>
    /// <param name="targetId">Which passkey; <see cref="Guid.Empty"/> when the change names none</param>
    /// <param name="sessionId">The asking session</param>
    /// <param name="nowUtc">The moment of the request</param>
    /// <returns>The announcement; null when the session is no longer active and nothing was written</returns>
    Task<AnnouncedSecurityChange?> AnnounceAsync(
        SignInEventKind kind, Guid targetId, Guid sessionId, DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>Whether a released announcement of this kind and target exists (it stays).</summary>
    /// <param name="kind">What was announced</param>
    /// <param name="targetId">Which passkey; <see cref="Guid.Empty"/> when the change names none</param>
    /// <param name="nowUtc">The moment of the request</param>
    Task<bool> IsReleasedAsync(SignInEventKind kind, Guid targetId, DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>Deletes a released announcement of this kind and target; true when one was deleted (used once).</summary>
    /// <param name="kind">What was announced</param>
    /// <param name="targetId">Which passkey; <see cref="Guid.Empty"/> when the change names none</param>
    /// <param name="nowUtc">The moment of the request</param>
    Task<bool> ConsumeAsync(SignInEventKind kind, Guid targetId, DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>The changes and passkeys that still wait at <paramref name="nowUtc"/>, for their reminders.</summary>
    /// <param name="nowUtc">The moment the state is taken at</param>
    Task<IReadOnlyList<PendingSecurityChange>> ListWaitingAsync(DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>
    /// Marks a reminder stage and writes its row of the sign-in log in one transaction, only while the change still waits (not cancelled,
    /// its wait not over) and no later stage was marked; true when this call did both. A failure writes neither, so the next run tries
    /// again.
    /// </summary>
    /// <param name="id">The pending change</param>
    /// <param name="stage">The reminder stage now sent</param>
    /// <param name="reminder">The row of the sign-in log</param>
    /// <param name="nowUtc">The moment the change must still wait at</param>
    Task<bool> RemindAsync(Guid id, short stage, SignInEvent reminder, DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>The open announcements (a waiting passkey only while it waits), the soonest first.</summary>
    /// <param name="nowUtc">The moment the state is taken at</param>
    Task<IReadOnlyList<PendingSecurityChange>> ListOpenAsync(DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>
    /// Cancels the recovery way in one transaction: deletes every announcement, deletes the passkeys still in their wait and revokes every
    /// active restricted session. With <paramref name="noticeSessionId"/> it also writes, in the same transaction, one notice per open
    /// announcement, waiting passkey and signed-out restricted session for that session (F47: the sign-in that cancelled shows what it
    /// cancelled until the owner confirms it).
    /// </summary>
    /// <param name="nowUtc">The moment, also the revocation time</param>
    /// <param name="noticeSessionId">The session that gets the notices; null for none</param>
    /// <returns>How many rows were deleted or revoked</returns>
    Task<int> CancelAllAsync(DateTime nowUtc, Guid? noticeSessionId, CancellationToken cancellationToken);
}
