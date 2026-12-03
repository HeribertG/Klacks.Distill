// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.RegularExpressions;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Assistant.Actions;

/// <summary>
/// The fixed domain of the value of each action kind, checked before a value is proposed, executed or written to the audit: fetch has
/// no value; note actions, spoken replies and automatic reading take "true" or "false"; the reading interval an integer from
/// <see cref="DistillSettingLimits.MinPollIntervalMinutes"/> to <see cref="DistillSettingLimits.MaxPollIntervalMinutes"/> minutes; the daily token limit an integer from
/// <see cref="DistillSettingLimits.MinDailyTokenBudget"/> (0 switches the AI off) to <see cref="DistillSettingLimits.MaxDailyTokenBudget"/>
/// in invariant digits; the note language a short language code; the voice one of <see cref="SpeechVoiceIds.All"/>. No value is longer
/// than <see cref="AssistantActionDefaults.MaxValueLength"/>.
/// </summary>
public static partial class AssistantActionValueRules
{
    public static bool IsValid(AssistantActionKind kind, string? value)
    {
        if (kind == AssistantActionKind.FetchNow)
        {
            return value is null;
        }

        if (value is null || value.Length > AssistantActionDefaults.MaxValueLength)
        {
            return false;
        }

        return kind switch
        {
            AssistantActionKind.NotesDone or AssistantActionKind.NotesKeptOpen or AssistantActionKind.SpokenReplies
                or AssistantActionKind.AutomaticReading =>
                value is AssistantActionDefaults.True or AssistantActionDefaults.False,
            AssistantActionKind.DailyTokenLimit => TryParseBudget(value, out _),
            AssistantActionKind.NoteLanguage => value.Length <= FieldLimits.LanguageLength && LanguageRule().IsMatch(value),
            AssistantActionKind.ReplyVoice => SpeechVoiceIds.All.Contains(value, StringComparer.Ordinal),
            AssistantActionKind.ReadingInterval => TryParseInterval(value, out _),
            _ => false,
        };
    }

    public static string Flag(bool value) => value ? AssistantActionDefaults.True : AssistantActionDefaults.False;

    public static bool IsTrue(string? value) => value == AssistantActionDefaults.True;

    public static string Budget(int tokens) => tokens.ToString(CultureInfo.InvariantCulture);

    public static bool TryParseBudget(string? value, out int tokens)
    {
        tokens = 0;
        return value is { Length: > 0 }
            && value.All(char.IsAsciiDigit)
            && int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out tokens)
            && tokens >= DistillSettingLimits.MinDailyTokenBudget
            && tokens <= DistillSettingLimits.MaxDailyTokenBudget;
    }

    public static string Interval(int minutes) => minutes.ToString(CultureInfo.InvariantCulture);

    public static bool TryParseInterval(string? value, out int minutes)
    {
        minutes = 0;
        return value is { Length: > 0 }
            && value.All(char.IsAsciiDigit)
            && int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out minutes)
            && minutes >= DistillSettingLimits.MinPollIntervalMinutes
            && minutes <= DistillSettingLimits.MaxPollIntervalMinutes;
    }

    [GeneratedRegex(DistillerDefaults.NoteLanguagePattern, RegexOptions.CultureInvariant)]
    private static partial Regex LanguageRule();
}
