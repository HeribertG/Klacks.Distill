// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Infrastructure.OwnerNotifications;

/// <summary>
/// What one call to the bot service came back with, before its answer is read: how it ended, the status, the capped body of an
/// accepted answer, and the flood wait of a refusal. Never printed with its body.
/// </summary>
/// <param name="Outcome">How the call ended</param>
/// <param name="Status">The HTTP status, or null when no answer came</param>
/// <param name="Body">The answer body of an accepted call, within its cap, otherwise null</param>
/// <param name="RetryAfterSeconds">The flood wait of a refusal, otherwise null</param>
/// <param name="LeadingBytes">The first bytes of an accepted answer that was too large to keep, otherwise null</param>
internal sealed record TelegramBotCallResult(
    OwnerNotificationDeliveryOutcome Outcome, HttpStatusCode? Status, byte[]? Body, int? RetryAfterSeconds, byte[]? LeadingBytes = null)
{
    public override string ToString() => $"{nameof(TelegramBotCallResult)} {Outcome}";
}
