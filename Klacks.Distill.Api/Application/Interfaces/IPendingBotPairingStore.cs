// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// The pairing in progress, in memory only: one at a time (a new one replaces the old), with a gate that lets one read of the bot's
/// messages run at a time.
/// </summary>
public interface IPendingBotPairingStore
{
    /// <param name="code">The one-time pairing code</param>
    /// <param name="startedUtc">When the pairing begins</param>
    /// <param name="expiresUtc">When the code stops working</param>
    PendingBotPairing Start(string code, DateTime startedUtc, DateTime expiresUtc);

    PendingBotPairing? Find();

    /// <returns>A lease that frees the gate when disposed, or null while another read runs</returns>
    IDisposable? TryBeginRead();

    /// <summary>
    /// Stores what a read found, but only while the pairing the read was made for is still the current one.
    /// </summary>
    /// <param name="read">The pairing the read was made for</param>
    /// <param name="nextOffset">Where the next read starts</param>
    /// <param name="candidate">The chat that sent the code, or null when none did</param>
    void RecordRead(PendingBotPairing read, long nextOffset, BotPairingCandidate? candidate);

    void Clear();
}
