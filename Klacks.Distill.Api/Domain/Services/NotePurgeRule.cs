// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// Decides what becomes of a message reference when its note expires (or, without a note, when the reference itself is 90 days old).
/// A reference of a chat account (Slack, Telegram) is removed once its message is older than the retention floor
/// (<see cref="RetentionFloor"/>: no chat reader takes such a message again, so nothing can be noted twice); before that only its note
/// is deleted. A mail reference is removed only when the mailbox cannot deliver it again: its UID is at or below the position stored
/// with the account under the same UID validity, or its UID validity differs from the stored one (the external id of anything fetched
/// now carries the current validity, so it can never match). Otherwise it is bared and a later run removes it once the position has
/// passed it. Chat or mail is decided by the account's kind, never by the platform (a mailbox reference may carry LinkedIn or Reddit).
/// </summary>
public static class NotePurgeRule
{
    public static bool IsChatKind(SourceKind kind) => kind is SourceKind.Slack or SourceKind.Telegram;

    /// <param name="candidate">The reference</param>
    /// <param name="floorUtc">The retention floor of this run (<see cref="RetentionFloor.Of"/>)</param>
    public static PurgeAction ActionFor(PurgeCandidate candidate, DateTime floorUtc)
    {
        if (IsChatKind(candidate.AccountKind))
        {
            return RetentionFloor.IsTooOld(candidate.ReceivedUtc, floorUtc) ? PurgeAction.Remove : PurgeAction.DeleteNoteOnly;
        }

        return MailboxHasPassed(candidate) ? PurgeAction.Remove : PurgeAction.Bare;
    }

    private static bool MailboxHasPassed(PurgeCandidate candidate)
    {
        if (!ExternalMessageId.TryParse(candidate.ExternalId, out var uidValidity, out var uid)
            || candidate.AccountUidValidity is not { } storedValidity)
        {
            return false;
        }

        return storedValidity != uidValidity || (candidate.AccountLastSeenUid is { } lastSeen && uid <= lastSeen);
    }
}
