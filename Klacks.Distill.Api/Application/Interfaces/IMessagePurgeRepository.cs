// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// The narrow access of the retention purge to message references and notes. The lists return ids, state and the account's mailbox
/// position only (never a sender, a subject or a text); <see cref="ApplyAsync"/> changes rows by id in one transaction.
/// </summary>
public interface IMessagePurgeRepository
{
    /// <summary>
    /// Lists up to <paramref name="take"/> references whose note has expired (<c>expires_utc</c> at or before <paramref name="nowUtc"/>),
    /// oldest expiry first.
    /// </summary>
    Task<List<PurgeCandidate>> ListWithExpiredNoteAsync(DateTime nowUtc, int take, CancellationToken cancellationToken);

    /// <summary>
    /// Lists up to <paramref name="take"/> references that have no note and are not bare yet, oldest first, each once it was created
    /// at or before <paramref name="createdAtOrBeforeUtc"/> (waiting, failed and bulk references); a reference of a chat account only once
    /// its message was also received at or before <paramref name="floorUtc"/>, so a reference the rule would keep is never listed. A
    /// pending chat reference whose message is that old is listed however recently it was created: the chat re-read no longer takes it
    /// (it lists the exact complement), so it would only wait unseen.
    /// </summary>
    Task<List<PurgeCandidate>> ListWaitingOlderThanAsync(
        DateTime createdAtOrBeforeUtc, DateTime floorUtc, int take, CancellationToken cancellationToken);

    /// <summary>
    /// Lists up to <paramref name="take"/> bare mail references (state expired) of enabled accounts, oldest first, after skipping the
    /// first <paramref name="skip"/> of that order, so a later run can page through them and remove those the mailbox position has
    /// passed meanwhile (a disabled account's position does not move, so its bare references would only fill the pages).
    /// </summary>
    Task<List<PurgeCandidate>> ListBareMailAsync(int skip, int take, CancellationToken cancellationToken);

    /// <summary>
    /// In one transaction: deletes the notes of <paramref name="bareIds"/> and <paramref name="noteOnlyIds"/>, turns the references of
    /// <paramref name="bareIds"/> into bare ones (state expired; sender name, sender address and subject emptied; thread timestamp,
    /// Message-ID and chat context set to null), then deletes <paramref name="removeIds"/> (their notes go with them by cascade).
    /// Nothing else changes.
    /// </summary>
    Task ApplyAsync(
        IReadOnlyCollection<Guid> removeIds, IReadOnlyCollection<Guid> bareIds, IReadOnlyCollection<Guid> noteOnlyIds,
        CancellationToken cancellationToken);
}
