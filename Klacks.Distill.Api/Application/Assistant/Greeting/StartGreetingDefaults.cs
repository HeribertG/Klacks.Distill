// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// The numbers and fixed words of the start greeting: the languages of the UI and how the model is told to write them, the hours at
/// which a day part ends, the importance from which a note is urgent, the window of the "new since" mark (24 hours back when it is
/// missing or unusable, never more than seven days), the limits of a model greeting (characters, lines, output tokens, sampling
/// temperature, seconds of the call) and the most model calls of one installation day.
/// </summary>

using System.Collections.Frozen;

namespace Klacks.Distill.Api.Application.Assistant.Greeting;

public static class StartGreetingDefaults
{
    public const int MorningEndsAtHour = 12;
    public const int AfternoonEndsAtHour = 18;

    public const int UrgentFromImportance = 4;

    public const int SinceFallbackHours = 24;
    public const int SinceMaxAgeDays = 7;

    public const int MaxChars = 400;
    public const int MaxLines = 2;
    public const int MaxOutputTokens = 200;
    public const double Temperature = 0.4;
    public const int ModelTimeLimitSeconds = 6;
    public const int MaxModelCallsPerDay = 3;

    public static readonly FrozenDictionary<string, string> LanguageNames = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["de"] = "German",
        ["en"] = "English",
        ["fr"] = "French",
        ["it"] = "Italian",
    }.ToFrozenDictionary(StringComparer.Ordinal);
}
