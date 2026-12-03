// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace Klacks.Distill.Api.Infrastructure.OwnerNotifications;

/// <summary>
/// The result of the identity call: the bot's public name. Nothing else of the answer is read.
/// </summary>
/// <param name="UserName">The bot's public name</param>
internal sealed record TelegramBotIdentityResult([property: JsonPropertyName("username")] string? UserName)
{
    public override string ToString() => nameof(TelegramBotIdentityResult);
}
