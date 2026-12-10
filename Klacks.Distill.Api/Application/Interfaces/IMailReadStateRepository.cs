// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Reads and writes what a source says about the read state and the answered flag of its notes: a mailbox (by UID validity and UID)
/// and, since feature F37, a Telegram or Slack account (by external id). The two writes are keyed by account and external id only, so
/// they serve both.
/// </summary>
public interface IMailReadStateRepository
{
    /// <summary>
    /// The notes of one mail account whose read state a pass checks, with their stored read state and Message-ID: not done, not
    /// deleted in the source (a deleted mail cannot come back under its UID), not expired at <paramref name="nowUtc"/>, received at or
    /// after <paramref name="receivedSinceUtc"/>, stored under <paramref name="uidValidity"/>. Gone last, everything else first
    /// (unknown, unread and read alike); within each, newest received first. The order does not depend on the note-state rule.
    /// </summary>
    Task<IReadOnlyList<MailReadStateCandidate>> ListCheckCandidatesAsync(
        Guid accountId, long uidValidity, DateTime receivedSinceUtc, DateTime nowUtc, int take, CancellationToken cancellationToken);

    /// <summary>
    /// Stores <paramref name="state"/> (read, unread, gone or deleted; never unknown) on the notes of the account with these external ids
    /// whose state differs: the state, the read time (now for read, gone and deleted, none for unread) and the check time. Nothing else of
    /// the note is written.
    /// </summary>
    /// <returns>The number of notes written</returns>
    Task<int> SaveReadStateAsync(
        Guid accountId, IReadOnlyList<string> externalIds, SourceReadState state, DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>
    /// Stores whether the owner answered the mail (IMAP <c>\Answered</c>) on the notes of the account with these external ids whose
    /// stored flag differs, with the check time. Nothing else of the note is written.
    /// </summary>
    /// <returns>The number of notes written</returns>
    Task<int> SaveAnsweredAsync(
        Guid accountId, IReadOnlyList<string> externalIds, bool answered, DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>
    /// The one note of a message reference as a check candidate, with the account it belongs to and whether the owner marked it
    /// done, or null when the reference has no note, or (with <paramref name="hideExpiredAtUtc"/>) its note is expired at that time.
    /// </summary>
    Task<MailRecheckTarget?> FindRecheckTargetAsync(Guid messageRefId, DateTime? hideExpiredAtUtc, CancellationToken cancellationToken);

    /// <summary>
    /// The notes of one Telegram or Slack account whose read state and answered flag a pass checks (feature F37): not done, not expired
    /// at <paramref name="nowUtc"/>, received at or after <paramref name="receivedSinceUtc"/>; newest received first, at most
    /// <paramref name="take"/>.
    /// </summary>
    Task<IReadOnlyList<ChatReadStateCandidate>> ListChatCheckCandidatesAsync(
        Guid accountId, DateTime receivedSinceUtc, DateTime nowUtc, int take, CancellationToken cancellationToken);

    /// <summary>
    /// The one note of a message reference as a chat check candidate, with the account it belongs to and whether the owner marked it
    /// done, or null when the reference has no note, or (with <paramref name="hideExpiredAtUtc"/>) its note is expired at that time.
    /// </summary>
    Task<ChatRecheckTarget?> FindChatRecheckTargetAsync(Guid messageRefId, DateTime? hideExpiredAtUtc, CancellationToken cancellationToken);

    /// <summary>
    /// Sets the notes of the account stored under another UID validity than <paramref name="uidValidity"/> back to unknown (their
    /// UIDs mean nothing any more), unless they are unknown already or deleted (a deletion was found by Message-ID in the trash, not
    /// by UID, so it stays true).
    /// </summary>
    /// <returns>The number of notes written</returns>
    Task<int> ForgetOtherUidValidityAsync(Guid accountId, long uidValidity, DateTime nowUtc, CancellationToken cancellationToken);
}
