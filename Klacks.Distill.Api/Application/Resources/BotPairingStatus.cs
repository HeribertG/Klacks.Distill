// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// Where a pairing stands: no pairing, waiting for the owner's message, a message received (with its time and the last digits of
/// the chat) or expired.
/// </summary>
/// <param name="State">Where the pairing stands</param>
/// <param name="ReceivedUtc">When the owner's message was sent, only once it was received</param>
/// <param name="ChatIdEnding">The last digits of the chat that wrote, only once a message was received</param>
public sealed record BotPairingStatus(BotPairingState State, DateTime? ReceivedUtc, string? ChatIdEnding)
{
    public override string ToString() => nameof(BotPairingStatus);
}
