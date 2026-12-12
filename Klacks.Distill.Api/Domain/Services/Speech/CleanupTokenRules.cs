// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Services.Speech;

/// <summary>
/// How the cleanup guard sees one token: its comparison key (a negation as its kind, so "keinen" and "keine" are equal; "ß" as "ss"),
/// whether it is strictly protected (a number, a negation, a word of a time idiom), whether it is a filler, its letters for a merge or
/// split ("host point" and "Hostpoint"), and whether two tokens fill the same slot of a self-correction (the same word, two numbers, or
/// two date words).
/// </summary>
public static class CleanupTokenRules
{
    private const string NegationKeyPrefix = "NEG:";
    private const string SharpS = "ß";
    private const string DoubleS = "ss";
    private const string Hyphen = "-";

    public static string KeyOf(CleanupToken token)
    {
        if (token.Kind != CleanupTokenKind.Word)
        {
            return token.Key;
        }

        return SpeechNegation.ClassOf(token.Key) is { } negation
            ? NegationKeyPrefix + negation
            : token.Key.Replace(SharpS, DoubleS, StringComparison.Ordinal);
    }

    public static bool IsProtected(CleanupToken token) =>
        token.Kind is CleanupTokenKind.Number or CleanupTokenKind.Idiom || SpeechNegation.ClassOf(token.Key) is not null;

    public static bool IsFiller(CleanupToken token) => token.Kind == CleanupTokenKind.Word && SpeechCleanupWords.Fillers.Contains(token.Key);

    public static string LettersOf(CleanupToken token) =>
        token.Key.Replace(SharpS, DoubleS, StringComparison.Ordinal).Replace(Hyphen, string.Empty, StringComparison.Ordinal);

    public static bool SameSlot(CleanupToken first, CleanupToken second)
    {
        if (first.Kind == CleanupTokenKind.Number && second.Kind == CleanupTokenKind.Number)
        {
            return true;
        }

        if (SpeechCleanupWords.DateWords.Contains(first.Key) && SpeechCleanupWords.DateWords.Contains(second.Key))
        {
            return true;
        }

        return string.Equals(KeyOf(first), KeyOf(second), StringComparison.Ordinal);
    }
}
