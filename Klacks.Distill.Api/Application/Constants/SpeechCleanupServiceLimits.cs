// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// How Distill talks to the local cleanup service: the one language it cleans (<see cref="Language"/>, German as <see cref="SpeechRules.German"/>; the word lists of the guard are
/// German only), the seconds a cleanup may take before the text stays as it is, the output tokens and the temperature of the call, how
/// many terms and characters of terms the dictionary line carries, the seconds of the health check of the settings, how much of an
/// answer is read, and the hint about slowness: of the last <see cref="SlowWindow"/> cleanups that reached the service, at least
/// <see cref="SlowThreshold"/> ran into the time limit. The hint never switches anything off.
/// </summary>
public static class SpeechCleanupServiceLimits
{
    public const string Language = SpeechRules.German;
    public const int TimeLimitSeconds = 3;
    public const int MaxOutputTokens = 512;
    public const double Temperature = 0;
    public const int MaxDictionaryTerms = 40;
    public const int MaxDictionaryChars = 1000;
    public const int HealthTimeoutSeconds = 2;
    public const int MaxAnswerBytes = 64 * 1024;
    public const int SlowWindow = 10;
    public const int SlowThreshold = 5;
}
