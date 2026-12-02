// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace Klacks.Distill.Api.Infrastructure.OwnerNotifications;

/// <summary>
/// One incoming update of the bot: its running number and, when it is a chat message, the message. The string form names the type
/// only, so nothing of an inbound message is ever printed.
/// </summary>
/// <param name="UpdateId">The running number of the update</param>
/// <param name="Message">The chat message of the update, otherwise null</param>
internal sealed record TelegramBotUpdate(
    [property: JsonPropertyName("update_id")] long UpdateId,
    [property: JsonPropertyName("message")] TelegramBotMessage? Message)
{
    public override string ToString() => nameof(TelegramBotUpdate);
}
