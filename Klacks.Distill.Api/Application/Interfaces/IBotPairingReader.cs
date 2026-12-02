// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// The two read calls of the pairing flow: ask whose bot a token is, and look for the chat that sent the one-time pairing code.
/// </summary>
public interface IBotPairingReader
{
    Task<BotIdentity> CheckTokenAsync(string botToken, CancellationToken cancellationToken);

    Task<BotPairingUpdatesRead> ReadStartUpdatesAsync(
        string botToken, long offset, string code, DateTime notBeforeUtc, CancellationToken cancellationToken);
}
