// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Where one read of a notification-list source starts: the account's <see cref="ChatCursorKind.NotificationList"/> row with an empty
/// conversation id (a row with another conversation id belongs to a second list of the account and is ignored), its stored id
/// when the provider's id rule accepts it (none: a first read), the backlog boundary and remaining budget, the read mode of the pass
/// (<see cref="NotificationReadModeRule"/>) and the window start: the boundary less the backlog days while budget remains, else the
/// boundary, never before the retention floor. Its string form shows neither the cursor nor the id.
/// </summary>
/// <param name="Stored">The notification-list cursor row, if any</param>
/// <param name="StoredId">Its last id when valid; null for a first read</param>
/// <param name="Boundary">The account's backlog boundary</param>
/// <param name="BacklogBudget">How many messages from before the boundary may still be taken</param>
/// <param name="ReadMode">How much of a message the pass reads</param>
/// <param name="WindowStart">The oldest time a first read takes</param>
internal sealed record NotificationReadContext(
    ChatCursor? Stored, string? StoredId, DateTime Boundary, int BacklogBudget, NotificationReadMode ReadMode, DateTime WindowStart)
{
    internal bool IsFirstRead => StoredId is null;

    /// <param name="account">The account read</param>
    /// <param name="mode">The mode the pass was given</param>
    /// <param name="cursors">The account's stored cursors</param>
    /// <param name="nowUtc">The time of the pass</param>
    /// <param name="isId">The provider's id rule</param>
    internal static NotificationReadContext Create(
        SourceAccount account, SourceProcessingMode mode, IReadOnlyList<ChatCursor> cursors, DateTime nowUtc, Func<string?, bool> isId)
    {
        var stored = cursors.FirstOrDefault(cursor =>
            cursor.CursorKind == ChatCursorKind.NotificationList && cursor.ConversationId.Length == 0);
        var boundary = ChatBacklog.BoundaryOf(account, nowUtc);
        var budget = ChatBacklog.Remaining(account, nowUtc);
        var floorUtc = RetentionFloor.Of(nowUtc, PipelineDefaults.NoteRetentionDays);
        return new NotificationReadContext(
            stored,
            isId(stored?.LastTs) ? stored!.LastTs : null,
            boundary,
            budget,
            NotificationReadModeRule.ReadModeOf(NotificationReadModeRule.StricterMode(mode, account), account),
            RetentionFloor.NoEarlierThan(budget > 0 ? ChatBacklog.WindowStart(boundary) : boundary, floorUtc));
    }

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append($"{nameof(IsFirstRead)} = {IsFirstRead}, {nameof(BacklogBudget)} = {BacklogBudget}, {nameof(ReadMode)} = {ReadMode}");
        return true;
    }
}
