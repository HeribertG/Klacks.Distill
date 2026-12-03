// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// What one read of the bot's incoming messages found.
/// </summary>
/// <param name="Outcome">How the call ended</param>
/// <param name="NextOffset">The offset to ask with next time: past every message that was seen</param>
/// <param name="Candidate">The chat that sent the pairing code, or null when none did</param>
public sealed record BotPairingUpdatesRead(OwnerNotificationDeliveryOutcome Outcome, long NextOffset, BotPairingCandidate? Candidate)
{
    public override string ToString() => nameof(BotPairingUpdatesRead);
}
