// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace Klacks.Distill.Api.Infrastructure.OwnerNotifications;

/// <summary>
/// The parts of an incoming chat message the pairing reads: when it was sent, the chat, the sender and the text (compared with the
/// pairing code and dropped). The sender's and the chat's names are not members, so they cannot be kept. The string form names the
/// type only.
/// </summary>
/// <param name="Date">When the message was sent, in seconds since 1970 UTC</param>
/// <param name="Chat">The chat the message came from</param>
/// <param name="From">The sender</param>
/// <param name="Text">The text of the message</param>
internal sealed record TelegramBotMessage(
    [property: JsonPropertyName("date")] long Date,
    [property: JsonPropertyName("chat")] TelegramBotChat? Chat,
    [property: JsonPropertyName("from")] TelegramBotUser? From,
    [property: JsonPropertyName("text")] string? Text)
{
    public override string ToString() => nameof(TelegramBotMessage);
}
