// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// The cursor of a source whose provider keeps a paged list of notifications: a <see cref="ChatCursorKind.NotificationList"/> row per
/// account with an empty thread; the notification list itself has an empty conversation id, a second list of the same account (such as
/// a chat history) names its own conversation id. <see cref="ChatCursor.LastTs"/> is the newest id handled and
/// <see cref="ChatCursor.LastActivityUtc"/> that item's creation time. The cursor is monotonic: an id that is not larger than
/// the stored one (by <see cref="CompareIds"/>) never moves it, and neither does a pass that read nothing nor a new value that is not
/// an id by the provider's id rule. A stored value that is not
/// an id by the provider's id rule is replaced by the first id. The ids of one provider are of one format whose ordinal order at equal
/// length is creation order: digit strings, or fixed-length, time-prefixed ids of one format; so a very large id from the provider is
/// accepted and then holds.
/// </summary>
public static class NotificationCursorRule
{
    /// <summary>
    /// Returns the cursor after a pass. The stored row is never changed; the result keeps its id, or is a new row when there is none.
    /// The notification id and its creation time move only together, and only forward.
    /// </summary>
    /// <param name="stored">The stored notification-list row of the account, or null</param>
    /// <param name="accountId">The account the cursor belongs to</param>
    /// <param name="lastId">Newest notification id handled in this pass, or null when the pass read nothing</param>
    /// <param name="lastCreatedUtc">Creation time of that notification</param>
    /// <param name="polledUtc">When the pass ran</param>
    /// <param name="isId">The provider's id rule (digit strings, or fixed-length, time-prefixed ids of one format); a new value it refuses
    /// never moves the cursor, a stored value it refuses is replaced</param>
    /// <param name="conversationId">The conversation id the row is written with: empty for the notification list (the default), a fixed
    /// key for a second list of the same account</param>
    public static ChatCursor Advance(
        ChatCursor? stored, Guid accountId, string? lastId, DateTime? lastCreatedUtc, DateTime polledUtc, Func<string?, bool> isId,
        string conversationId = "")
    {
        var moves = lastId is not null && isId(lastId) && (!isId(stored?.LastTs) || CompareIds(lastId, stored!.LastTs!) > 0);
        return new ChatCursor
        {
            Id = stored?.Id ?? Guid.NewGuid(),
            SourceAccountId = accountId,
            CursorKind = ChatCursorKind.NotificationList,
            ConversationId = conversationId,
            ThreadTs = string.Empty,
            ConversationLabel = stored?.ConversationLabel ?? string.Empty,
            LastTs = moves ? lastId : stored?.LastTs,
            LastActivityUtc = moves ? lastCreatedUtc : stored?.LastActivityUtc,
            LastPolledUtc = polledUtc,
            FollowUntilUtc = stored?.FollowUntilUtc,
        };
    }

    /// <summary>
    /// Orders two ids of one provider (digit strings, or fixed-length, time-prefixed ids of one format): the shorter is smaller, equal
    /// lengths compare ordinally.
    /// </summary>
    public static int CompareIds(string left, string right) =>
        left.Length != right.Length
            ? left.Length.CompareTo(right.Length)
            : Math.Sign(string.CompareOrdinal(left, right));
}
