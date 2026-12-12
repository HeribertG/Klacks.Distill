// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Services.Speech;

/// <summary>
/// Decides whether the text a local cleanup model wrote may replace a recognised German text (the structure guard of the dictation
/// cleanup). Both texts are split into tokens with every number turned into its value (<see cref="CleanupTokenizer"/>); letter case
/// and punctuation are free. The tokens are aligned from the back (<see cref="CleanupAlignment"/>, both tie orders) and the cleaned
/// text is accepted when one alignment explains every change with allowed edits only:
/// R1 nothing is added (a word dropped in a self-correction may stand again only behind the start of the repair);
/// R2 a word is replaced only by a term of the name list whose phonetic code (<see cref="ColognePhonetic"/>) is equal or one off, at
/// most 15 % of the tokens (at least one), and a protected word (number, negation, time idiom) is never replaced;
/// R3 and R4 only fillers, repetitions and self-corrections are dropped (<see cref="CleanupDeletedRun"/>);
/// R5 at most half of the content words are lost;
/// R6 a text of at most four tokens loses fillers only, without any replacement, merge or split.
/// Joining or splitting words with the same letters ("host point" and "Hostpoint") is free for words that are not protected. An empty
/// answer and a recognised text of more than <see cref="SpeechCleanupLimits.MaxTokens"/> tokens are refused. The guard checks the
/// form of the text, not its meaning: "ich sage nein, ich komme nicht" may still become "Ich komme nicht.", and two terms with the same
/// code (Klacks and Klacksy) cannot be told apart. Ported from the measured prototype (rules of 2026-12-12).
/// </summary>
public static class SpeechCleanupGuard
{
    /// <summary>Whether a recognised text is short enough to be judged at all, so a longer one is never sent to the model.</summary>
    /// <param name="recognised">The text after the name list</param>
    public static bool CanJudge(string recognised) => CleanupTokenizer.Tokenize(recognised).Count <= SpeechCleanupLimits.MaxTokens;

    /// <param name="recognised">The text after the name list</param>
    /// <param name="cleaned">The cleaned answer of the model</param>
    /// <param name="terms">The terms of the name list; only those that are one word may replace a recognised word</param>
    public static SpeechCleanupVerdict Judge(string recognised, string? cleaned, IEnumerable<string> terms)
    {
        if (string.IsNullOrWhiteSpace(cleaned))
        {
            return SpeechCleanupVerdict.Refuse(SpeechCleanupRules.Empty);
        }

        var raw = CleanupTokenizer.Tokenize(recognised);
        var output = CleanupTokenizer.Tokenize(cleaned);
        if (output.Count == 0)
        {
            return SpeechCleanupVerdict.Refuse(SpeechCleanupRules.Empty);
        }

        if (raw.Count > SpeechCleanupLimits.MaxTokens || output.Count > SpeechCleanupLimits.MaxTokens)
        {
            return SpeechCleanupVerdict.Refuse(SpeechCleanupRules.TooLong);
        }

        var context = new CleanupComparison(raw, output, Glossary(terms));
        var first = context.Check(CleanupAlignment.FromBack(context.RawKeys, context.OutputKeys, preferInsert: false));
        if (first.Accepted)
        {
            return first;
        }

        var second = context.Check(CleanupAlignment.FromBack(context.RawKeys, context.OutputKeys, preferInsert: true));
        return second.Accepted ? second : first;
    }

    private static HashSet<string> Glossary(IEnumerable<string> terms)
    {
        var glossary = new HashSet<string>(StringComparer.Ordinal);
        foreach (var term in terms)
        {
            var tokens = CleanupTokenizer.Tokenize(term);
            if (tokens.Count == 1 && tokens[0].Kind == CleanupTokenKind.Word)
            {
                glossary.Add(tokens[0].Key);
            }
        }

        return glossary;
    }
}
