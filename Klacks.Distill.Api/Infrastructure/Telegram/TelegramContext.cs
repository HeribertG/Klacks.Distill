// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Infrastructure.Telegram;

/// <summary>
/// Builds the context lines of a Telegram message for the prompt, only in a pass that reads the text: for a direct message the
/// <see cref="TelegramDefaults.ContextMessages"/> messages of the same chat before it, for a group mention or reply the message it
/// replies to. A line is a message with a sender and a text, not a service message, newer than the retention floor, not sent by a bot
/// while the account does not read bots, and not one whose external id is excluded from AI (neither its text nor its sender name ever
/// becomes context). Every line carries the message's own external id, so the model-facing guard can recognise it, and its send time, which the message
/// processor needs for the retention floor (the id does not carry it); names are cleaned
/// as everywhere (<see cref="TelegramPass.CleanName"/>) and never a numeric id.
/// </summary>
internal static class TelegramContext
{
    /// <param name="pass">The pass: users, bot switch, retention floor and the external ids excluded from AI</param>
    /// <param name="peerKey">The chat's peer key</param>
    /// <param name="chatMessages">Messages of the chat in any order, possibly with duplicates</param>
    /// <param name="beforeId">The message whose context is wanted; only older ones count</param>
    internal static IReadOnlyList<ChatContextLine> Earlier(
        TelegramPass pass, string peerKey, IReadOnlyList<TelegramMessageInfo> chatMessages, int beforeId) =>
        chatMessages.Where(message => message.Id < beforeId && IsContext(pass, peerKey, message))
            .DistinctBy(message => message.Id)
            .OrderBy(message => message.Id)
            .TakeLast(TelegramDefaults.ContextMessages)
            .Select(message => Line(pass, peerKey, message))
            .ToList();

    /// <param name="pass">The pass</param>
    /// <param name="peerKey">The chat's peer key</param>
    /// <param name="replied">The message that was replied to, null when Telegram did not return it</param>
    internal static IReadOnlyList<ChatContextLine> Replied(TelegramPass pass, string peerKey, TelegramMessageInfo? replied) =>
        replied is not null && IsContext(pass, peerKey, replied) ? [Line(pass, peerKey, replied)] : [];

    internal static bool HasEnoughBefore(TelegramPass pass, string peerKey, IReadOnlyList<TelegramMessageInfo> chatMessages, int beforeId) =>
        Earlier(pass, peerKey, chatMessages, beforeId).Count >= TelegramDefaults.ContextMessages;

    private static bool IsContext(TelegramPass pass, string peerKey, TelegramMessageInfo message) =>
        !message.IsService
        && message.SenderUserId is > 0
        && message.Text.Length > 0
        && !RetentionFloor.IsTooOld(message.DateUtc, pass.FloorUtc)
        && (pass.IncludeBots || !IsBot(pass, message))
        && !pass.AiExcluded.Contains(TelegramMessageId.Build(peerKey, message.Id));

    private static bool IsBot(TelegramPass pass, TelegramMessageInfo message) =>
        message.SenderUserId is { } sender && pass.Users.TryGetValue(sender, out var user) && user.IsBot;

    private static ChatContextLine Line(TelegramPass pass, string peerKey, TelegramMessageInfo message)
    {
        var user = message.SenderUserId is { } sender ? pass.Users.GetValueOrDefault(sender) : null;
        return new ChatContextLine(
            TelegramMessageId.Build(peerKey, message.Id), TelegramPass.CleanName(user?.Name), message.Text, user?.IsBot == true, message.DateUtc);
    }
}
