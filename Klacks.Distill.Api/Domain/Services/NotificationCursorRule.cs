// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// The cursor of a source whose provider keeps a paged list of notifications: one <see cref="ChatCursorKind.NotificationList"/> row per
/// account with an empty conversation id and thread. <see cref="ChatCursor.LastTs"/> is the newest notification id handled and
/// <see cref="ChatCursor.LastActivityUtc"/> that notification's creation time. The cursor is monotonic: an id that is not larger than
/// the stored one (by <see cref="CompareIds"/>) never moves it, and neither does a pass that read nothing nor a new value that is not
/// an id by the provider's id rule. A stored value that is not
/// an id by the provider's id rule is replaced by the first id. The ids are digit strings, so a very large id from the provider is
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
    /// <param name="isId">The provider's id rule (ids are digit strings); a new value it refuses never moves the cursor, a stored value
    /// it refuses is replaced</param>
    public static ChatCursor Advance(
        ChatCursor? stored, Guid accountId, string? lastId, DateTime? lastCreatedUtc, DateTime polledUtc, Func<string?, bool> isId)
    {
        var moves = lastId is not null && isId(lastId) && (!isId(stored?.LastTs) || CompareIds(lastId, stored!.LastTs!) > 0);
        return new ChatCursor
        {
            Id = stored?.Id ?? Guid.NewGuid(),
            SourceAccountId = accountId,
            CursorKind = ChatCursorKind.NotificationList,
            ConversationId = string.Empty,
            ThreadTs = string.Empty,
            ConversationLabel = stored?.ConversationLabel ?? string.Empty,
            LastTs = moves ? lastId : stored?.LastTs,
            LastActivityUtc = moves ? lastCreatedUtc : stored?.LastActivityUtc,
            LastPolledUtc = polledUtc,
            FollowUntilUtc = stored?.FollowUntilUtc,
        };
    }

    /// <summary>
    /// Orders two digit-string ids: the shorter is smaller, equal lengths compare ordinally.
    /// </summary>
    public static int CompareIds(string left, string right) =>
        left.Length != right.Length
            ? left.Length.CompareTo(right.Length)
            : Math.Sign(string.CompareOrdinal(left, right));
}
