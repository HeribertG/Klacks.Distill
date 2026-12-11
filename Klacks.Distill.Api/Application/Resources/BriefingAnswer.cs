// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The briefing since the owner's last look.
/// </summary>
/// <param name="Offered">True when the UI should offer the briefing on its own: there are new notes and the pause since the last look
/// is over (or there was no look yet)</param>
/// <param name="SinceUtc">Notes written after this instant count as new</param>
/// <param name="UntilUtc">The instant the answer was read at; the UI sends it back with "seen"</param>
/// <param name="NewCount">How many new open notes there are in all</param>
/// <param name="Points">At most seven of them, the urgent group first, then grouped by sender</param>
/// <param name="PauseHours">The effective pause in hours</param>
public sealed record BriefingAnswer(
    bool Offered, DateTime SinceUtc, DateTime UntilUtc, int NewCount, IReadOnlyList<BriefingPoint> Points, int PauseHours);
