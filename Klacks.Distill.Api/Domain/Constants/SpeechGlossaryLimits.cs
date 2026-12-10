// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Constants;

/// <summary>
/// The limits of the name list of the speech input: the length of a term and of a mishearing, how many mishearings one entry holds,
/// how many entries the owner may add, how many sender names the list takes from recent messages, how many days back those count, and
/// how long the replacement may search one text before it gives up and leaves the text as it is.
/// </summary>
public static class SpeechGlossaryLimits
{
    public const int MaxTermLength = 60;
    public const int MaxMishearings = 10;
    public const int MaxOwnEntries = 100;
    public const int MaxSenderNames = 50;
    public const int SenderWindowDays = 30;
    public const int MatchTimeoutMilliseconds = 200;
}
