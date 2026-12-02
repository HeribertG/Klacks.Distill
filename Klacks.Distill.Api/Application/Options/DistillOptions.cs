// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;

namespace Klacks.Distill.Api.Application.Options;

public sealed class DistillOptions
{
    public const string SectionName = "Distill";

    public const int MinPollIntervalMinutes = 1;

    private const int DefaultPollIntervalMinutes = 15;
    private const int DefaultDailyTokenBudget = 2_000_000;

    public string TimeZoneId { get; set; } = TimeZoneInfo.Utc.Id;

    /// <summary>
    /// Fallback minutes between two automatic passes, used until the owner stores an interval in the settings.
    /// </summary>
    public int PollIntervalMinutes { get; set; } = DefaultPollIntervalMinutes;

    /// <summary>
    /// Operator kill switch: false stops the automatic passes whatever the owner chose in the settings, and the settings page says so.
    /// True (the default) leaves the decision to the owner's switch.
    /// </summary>
    public bool PollingEnabled { get; set; } = true;

    public int DailyTokenBudget { get; set; } = DefaultDailyTokenBudget;

    /// <summary>
    /// Language code (BCP-47 or ISO 639-1) in which every note is written. A value that is not a short language code falls back to the default.
    /// </summary>
    public string NoteLanguage { get; set; } = DistillerDefaults.DefaultNoteLanguage;

    /// <summary>
    /// Whether the retention purge runs: every note is deleted 90 days after it was written, with its message reference (and the
    /// mail's Message-ID), and the note list and its counts stop showing it from then on. Deleting is final. The retention floor for chat
    /// messages is always on, whatever this says. On by default (owner decision of 2026-11-29); the emergency brake is the configuration
    /// key <c>Distill:NotePurgeEnabled</c> set to <c>false</c> (for example in the user secrets of the API project) and a restart.
    /// </summary>
    public bool NotePurgeEnabled { get; set; } = true;
}
