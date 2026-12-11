// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The body of "seen": the end of the window the shown briefing was read for (<see cref="BriefingAnswer.UntilUtc"/>). Optional; without
/// it the mark is now.
/// </summary>
public sealed class BriefingSeenInput
{
    public DateTimeOffset? UntilUtc { get; set; }
}
