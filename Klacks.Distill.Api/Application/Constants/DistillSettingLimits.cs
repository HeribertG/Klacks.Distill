// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

public static class DistillSettingLimits
{
    public const int MinDailyTokenBudget = 0;
    public const int MaxDailyTokenBudget = 100_000_000;
    public const int MinPollIntervalMinutes = 5;
    public const int MaxPollIntervalMinutes = 1440;
}
