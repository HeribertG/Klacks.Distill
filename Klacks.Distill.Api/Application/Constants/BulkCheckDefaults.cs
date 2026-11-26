// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

public static class BulkCheckDefaults
{
    public const int MaxOutputTokens = 30;
    public const double Temperature = 0.0;
    public const int MaxCheckTries = 3;
    public const int RecheckLimitPerAccount = 10;
}
