// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Interfaces;

public interface IMailReadStateRepository
{
    /// <summary>
    /// The external ids of the notes of one mail account whose read state a pass checks: not done, not expired at
    /// <paramref name="nowUtc"/>, received at or after <paramref name="receivedSinceUtc"/>, stored under
    /// <paramref name="uidValidity"/>. Gone last, everything else first (unknown, unread and read alike); within each, newest received
    /// first. The order does not depend on the note-state rule.
    /// </summary>
    Task<IReadOnlyList<string>> ListCheckCandidatesAsync(
        Guid accountId, long uidValidity, DateTime receivedSinceUtc, DateTime nowUtc, int take, CancellationToken cancellationToken);

    /// <summary>
    /// Stores <paramref name="state"/> (read, unread or gone; never unknown) on the notes of the account with these external ids
    /// whose state differs: the state, the read time (now for read and gone, none for unread) and the check time. Nothing else of
    /// the note is written.
    /// </summary>
    /// <returns>The number of notes written</returns>
    Task<int> SaveReadStateAsync(
        Guid accountId, IReadOnlyList<string> externalIds, SourceReadState state, DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>
    /// Sets the notes of the account stored under another UID validity than <paramref name="uidValidity"/> back to unknown (their
    /// UIDs mean nothing any more), unless they are unknown already.
    /// </summary>
    /// <returns>The number of notes written</returns>
    Task<int> ForgetOtherUidValidityAsync(Guid accountId, long uidValidity, DateTime nowUtc, CancellationToken cancellationToken);
}
