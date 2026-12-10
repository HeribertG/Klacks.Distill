// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Infrastructure.Slack;

/// <summary>
/// When a Slack message counts as answered by the owner (feature F37, owner decision of 2026-12-10): in a direct or group conversation,
/// any later message of his in that conversation; anywhere else (a mention or a thread reply in a channel), only a later message of his
/// in the thread of that message (its thread, or the thread it starts). A later message of his elsewhere in a busy channel never counts.
/// Timestamps are compared as numbers (<see cref="SlackTimestamp"/>), thread roots as Slack's exact strings.
/// </summary>
internal static class SlackAnswerRule
{
    /// <param name="context">Where the message reached the owner; null when not stored (then only the thread rule applies)</param>
    /// <returns>True for a direct or group conversation</returns>
    internal static bool IsDirect(ChatContext? context) => context is ChatContext.DirectMessage or ChatContext.GroupMessage;

    /// <param name="own">The owner's own messages that were seen</param>
    /// <param name="conversationId">The message's conversation</param>
    /// <param name="ts">The message's timestamp</param>
    /// <param name="threadTs">The thread the message sits in, or null</param>
    /// <param name="direct">True for a direct or group conversation (<see cref="IsDirect"/>)</param>
    internal static bool IsAnswered(IEnumerable<SlackOwnMessage> own, string conversationId, string ts, string? threadTs, bool direct)
    {
        var root = threadTs ?? ts;
        return own.Any(message =>
            string.Equals(message.ConversationId, conversationId, StringComparison.Ordinal)
            && SlackTimestamp.IsNewer(message.Ts, ts)
            && (direct || string.Equals(message.ThreadRoot, root, StringComparison.Ordinal)));
    }
}
