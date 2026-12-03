// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace Klacks.Distill.Api.Infrastructure.OwnerNotifications;

/// <summary>
/// The sender of an incoming message: its number and whether it is a bot. No name is read.
/// </summary>
/// <param name="Id">The sender's number</param>
/// <param name="IsBot">True when the sender is a bot</param>
internal sealed record TelegramBotUser(
    [property: JsonPropertyName("id")] long Id,
    [property: JsonPropertyName("is_bot")] bool IsBot)
{
    public override string ToString() => nameof(TelegramBotUser);
}
