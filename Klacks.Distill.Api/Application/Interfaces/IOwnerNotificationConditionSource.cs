// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// The two reads of the notification detector that need the database: the open notes with a near deadline and the status of every
/// enabled account. Both return ids, dates, kinds and codes only, never a name, a subject or a text.
/// </summary>
public interface IOwnerNotificationConditionSource
{
    /// <summary>
    /// The notes that are not done and not expired at <paramref name="nowUtc"/> whose deadline lies in the given range, both ends included.
    /// </summary>
    /// <param name="from">First calendar day of the range</param>
    /// <param name="to">Last calendar day of the range</param>
    /// <param name="nowUtc">The instant at which a note counts as expired</param>
    Task<IReadOnlyList<(Guid NoteId, DateOnly Deadline)>> ListOpenDeadlinesAsync(
        DateOnly from, DateOnly to, DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>
    /// The sign-in flag, the last error code or exception type name and the time of the last read of every enabled source account.
    /// </summary>
    Task<IReadOnlyList<(Guid AccountId, SourceKind Kind, bool NeedsSignIn, string? LastError, DateTime? LastSyncUtc)>> ListEnabledAccountStatesAsync(
        CancellationToken cancellationToken);
}
