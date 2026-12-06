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
    /// of the owner row, so two requests announce once.
    /// </summary>
    /// <param name="kind">What is announced</param>
    /// <param name="targetId">Which passkey; <see cref="Guid.Empty"/> when the change names none</param>
    /// <param name="nowUtc">The moment of the request</param>
    Task<AnnouncedSecurityChange> AnnounceAsync(SignInEventKind kind, Guid targetId, DateTime nowUtc, CancellationToken cancellationToken);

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

    /// <summary>The open announcements, the soonest first.</summary>
    /// <param name="nowUtc">The moment the state is taken at</param>
    Task<IReadOnlyList<PendingSecurityChange>> ListOpenAsync(DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>
    /// Cancels the recovery way in one transaction: deletes every announcement, deletes the passkeys still in their wait and revokes every
    /// active restricted session.
    /// </summary>
    /// <param name="nowUtc">The moment, also the revocation time</param>
    /// <returns>How many rows were deleted or revoked</returns>
    Task<int> CancelAllAsync(DateTime nowUtc, CancellationToken cancellationToken);
}
