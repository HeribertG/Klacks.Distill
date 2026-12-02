// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The chat that sent the pairing code: its number and the time of the message, nothing else (no name, no text). The string form
/// names the type only.
/// </summary>
/// <param name="ChatId">The private chat that sent the code</param>
/// <param name="ReceivedUtc">When the message was sent, in UTC</param>
public sealed record BotPairingCandidate(long ChatId, DateTime ReceivedUtc)
{
    public override string ToString() => nameof(BotPairingCandidate);
}
