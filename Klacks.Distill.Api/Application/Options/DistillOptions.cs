// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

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
}
