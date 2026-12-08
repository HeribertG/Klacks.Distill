// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.ChannelSetup;

/// <summary>
/// Whether a kind can be connected on this installation now.
/// </summary>
/// <param name="Available">True when the add dialog of the kind can be used</param>
/// <param name="Reason">Why not; null when available</param>
/// <param name="LimitKey">UI key of a limitation that leaves the kind available (Microsoft sign-in missing for mail); null otherwise</param>
/// <param name="Installable">Distill can install the missing helper itself (Signal)</param>
/// <param name="UpdateAvailable">An older installed helper is there; installing replaces it</param>
public sealed record ChannelAvailability(
    bool Available, ChannelUnavailableReason? Reason, string? LimitKey, bool Installable = false, bool UpdateAvailable = false);
