// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// Limits of the briefing ("Seit deinem letzten Besuch"): the sentence length the prompt asks for, the pause after which the briefing
/// is offered, the window of a missing or very old mark and the number of points shown.
/// </summary>
public static class BriefingDefaults
{
    public const int SentenceChars = 140;
    public const int SenderChars = 60;
    public const int PauseHours = 3;
    public const int MinPauseHours = 1;
    public const int MaxPauseHours = 24;
    public const int SinceFallbackHours = 24;
    public const int SinceMaxAgeDays = 7;
    public const int MaxPoints = 7;
    public const int UrgentFromImportance = 4;
}
