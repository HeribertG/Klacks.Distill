// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The answer to "whose token is this": the bot's public name when the call was accepted and the name passes the name rule.
/// </summary>
/// <param name="Outcome">How the call ended; only <c>Delivered</c> carries a name</param>
/// <param name="UserName">The bot's public name, otherwise null</param>
public sealed record BotIdentity(OwnerNotificationDeliveryOutcome Outcome, string? UserName)
{
    public override string ToString() => nameof(BotIdentity);
}
