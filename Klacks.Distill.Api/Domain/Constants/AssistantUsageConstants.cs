// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Constants for estimating the token use of an assistant call when a provider reports none.
/// CharsPerTokenEstimate is a deliberately low guess (fewer characters per token means more tokens), so an estimate errs on
/// the side of counting too much against the daily budget.
/// </summary>

namespace Klacks.Distill.Api.Domain.Constants;

public static class AssistantUsageConstants
{
    public const int CharsPerTokenEstimate = 3;
}
