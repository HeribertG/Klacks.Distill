// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Estimates the token count of a text from its length, for providers that report no usage on a stream.
/// @param chars - Number of characters of the text
/// </summary>

using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Domain.Services.Assistant;

public static class UsageEstimate
{
    public static int Tokens(int chars) =>
        chars <= 0 ? 0 : (chars + AssistantUsageConstants.CharsPerTokenEstimate - 1) / AssistantUsageConstants.CharsPerTokenEstimate;
}
