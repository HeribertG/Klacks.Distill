// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

public static class DistillerDefaults
{
    public const int MaxAttempts = 2;
    public const int MaxBodyChars = 6000;
    public const int MaxOutputTokens = 600;
    public const double Temperature = 0.1;
    public const int MinImportance = 1;
    public const int MaxImportance = 5;
    public const string DeadlineFormat = "yyyy-MM-dd";
}
