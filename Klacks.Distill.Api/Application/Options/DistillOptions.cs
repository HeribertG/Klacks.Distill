// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;

namespace Klacks.Distill.Api.Application.Options;

public sealed class DistillOptions
{
    public const string SectionName = "Distill";

    public const int MinPollIntervalMinutes = 1;

    private const int DefaultPollIntervalMinutes = 5;
    private const int DefaultDailyTokenBudget = 2_000_000;

    public string TimeZoneId { get; set; } = TimeZoneInfo.Utc.Id;

    public int PollIntervalMinutes { get; set; } = DefaultPollIntervalMinutes;

    public bool PollingEnabled { get; set; } = true;

    public int DailyTokenBudget { get; set; } = DefaultDailyTokenBudget;

    /// <summary>
    /// Language code (BCP-47 or ISO 639-1) in which every note is written. A value that is not a short language code falls back to the default.
    /// </summary>
    public string NoteLanguage { get; set; } = DistillerDefaults.DefaultNoteLanguage;
}
