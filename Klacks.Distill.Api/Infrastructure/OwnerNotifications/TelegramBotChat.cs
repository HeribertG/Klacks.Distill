// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace Klacks.Distill.Api.Infrastructure.OwnerNotifications;

/// <summary>
/// The chat of an incoming message: its number and kind. No title or name is read.
/// </summary>
/// <param name="Id">The chat number</param>
/// <param name="Type">The kind of chat, <c>private</c> for a one-to-one chat</param>
internal sealed record TelegramBotChat(
    [property: JsonPropertyName("id")] long Id,
    [property: JsonPropertyName("type")] string? Type)
{
    public override string ToString() => nameof(TelegramBotChat);
}
