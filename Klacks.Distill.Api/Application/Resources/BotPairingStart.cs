// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The start of a pairing: the link that opens the owner's bot with the one-time code, and when the code stops working. The link
/// holds the code, so the string form names the type only.
/// </summary>
/// <param name="DeepLink">The address that opens the bot with the pairing code</param>
/// <param name="ExpiresUtc">When the code stops working</param>
public sealed record BotPairingStart(string DeepLink, DateTime ExpiresUtc)
{
    public override string ToString() => nameof(BotPairingStart);
}
