// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Settles the pause after which the briefing is offered: the stored hours when they lie in the allowed range, the default otherwise.
/// </summary>
internal static class BriefingPauseRule
{
    /// <param name="stored">The stored hours; null when the owner never changed them</param>
    internal static int Resolve(int? stored) =>
        stored is { } hours and >= BriefingDefaults.MinPauseHours and <= BriefingDefaults.MaxPauseHours ? hours : BriefingDefaults.PauseHours;
}
