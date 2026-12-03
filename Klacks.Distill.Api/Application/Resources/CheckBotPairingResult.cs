// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The answer to one look at the pairing: either the status, or "busy" when another look was still running (nothing was asked of
/// the bot service then).
/// </summary>
/// <param name="Busy">True when another look was running</param>
/// <param name="Status">Where the pairing stands; meaningful only when not busy</param>
public sealed record CheckBotPairingResult(bool Busy, BotPairingStatus Status);
