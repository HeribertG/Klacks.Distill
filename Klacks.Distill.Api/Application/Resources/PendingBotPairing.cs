// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The one pairing in progress, in memory only: the one-time code, when it began and ends, the offset the next read of the bot's
/// messages starts at, and the chat that sent the code once it did. The string form names the type only, so the code never reaches a
/// log.
/// </summary>
/// <param name="Code">The one-time pairing code</param>
/// <param name="StartedUtc">When the pairing began</param>
/// <param name="ExpiresUtc">When the code stops working</param>
/// <param name="Offset">Where the next read of the bot's messages starts</param>
/// <param name="Candidate">The chat that sent the code, or null while none did</param>
public sealed record PendingBotPairing(string Code, DateTime StartedUtc, DateTime ExpiresUtc, long Offset, BotPairingCandidate? Candidate)
{
    public override string ToString() => nameof(PendingBotPairing);
}
