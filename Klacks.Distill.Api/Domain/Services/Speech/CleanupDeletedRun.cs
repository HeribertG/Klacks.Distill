// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Domain.Services.Speech;

/// <summary>
/// Judges one run of consecutive recognised tokens the cleaned text left out (rules R3 and R4 of the cleanup guard). Allowed are
/// fillers only; a repetition of the one to three words that follow (fillers between them do not count); and a self-correction: the
/// run holds a correction word ("nee", "nein", "quatsch", "sorry", "falsch", "warte", "korrektur", "ich meine", "besser gesagt") with
/// at least one dropped content word and no negation before it, text is kept after the run, the repair takes up the same slot as the
/// first dropped content word (the same word, a number for a number, a date word for a date word), at most ten content words are
/// dropped, and no protected word after the correction word is dropped. Any other run is refused.
/// </summary>
/// <param name="Allowed">True when the run may be dropped</param>
/// <param name="Rule">The rule that refused it; empty when allowed</param>
/// <param name="FillersOnly">The run holds fillers only</param>
/// <param name="Reusable">For a self-correction: the words of the run that may stand again behind the repair (a separable verb)</param>
public sealed record CleanupDeletedRun(bool Allowed, string Rule, bool FillersOnly, IReadOnlySet<string> Reusable)
{
    private static readonly IReadOnlySet<string> None = new HashSet<string>(StringComparer.Ordinal);

    /// <param name="recognised">All recognised tokens</param>
    /// <param name="run">The indexes of the dropped tokens, consecutive and ascending</param>
    /// <param name="keptAfter">True when a recognised token after the run is kept</param>
    public static CleanupDeletedRun Judge(IReadOnlyList<CleanupToken> recognised, IReadOnlyList<int> run, bool keptAfter)
    {
        var tokens = run.Select(index => recognised[index]).ToList();
        var content = tokens.Where(token => !CleanupTokenRules.IsFiller(token)).ToList();
        if (content.Count == 0)
        {
            return new CleanupDeletedRun(true, string.Empty, true, None);
        }

        var following = recognised.Skip(run[^1] + 1).Where(token => !CleanupTokenRules.IsFiller(token)).ToList();
        if (IsRepetition(content, following))
        {
            return Allow(None);
        }

        for (var index = 0; index < tokens.Count; index++)
        {
            var width = CorrectionWidthAt(tokens, index);
            if (width == 0)
            {
                continue;
            }

            var before = tokens.Take(index).Where(token => !CleanupTokenRules.IsFiller(token)).ToList();
            if (before.Count == 0
                || before.Any(token => SpeechNegation.ClassOf(token.Key) is not null)
                || !keptAfter
                || following.Count == 0
                || !CleanupTokenRules.SameSlot(before[0], following[0])
                || content.Count > SpeechCleanupLimits.MaxCorrectionWords
                || tokens.Skip(index + width).Any(token => CleanupTokenRules.IsProtected(token) && !SpeechCleanupWords.CorrectionWords.Contains(token.Key)))
            {
                return Refuse(SpeechCleanupRules.SelfCorrection);
            }

            return Allow(tokens.Where(token => !CleanupTokenRules.IsProtected(token)).Select(token => token.Key).ToHashSet(StringComparer.Ordinal));
        }

        return Refuse(SpeechCleanupRules.AllowedDeletion);
    }

    private static bool IsRepetition(List<CleanupToken> content, List<CleanupToken> following)
    {
        for (var width = 1; width <= SpeechCleanupLimits.MaxRepeatedWords; width++)
        {
            if (following.Count >= width
                && content.Count % width == 0
                && content.Select((token, index) => token.Key == following[index % width].Key).All(same => same))
            {
                return true;
            }
        }

        return false;
    }

    private static int CorrectionWidthAt(List<CleanupToken> tokens, int index)
    {
        if (SpeechCleanupWords.CorrectionWords.Contains(tokens[index].Key))
        {
            return 1;
        }

        foreach (var phrase in SpeechCleanupWords.CorrectionPhrases)
        {
            if (index + phrase.Length <= tokens.Count
                && phrase.Select((word, offset) => tokens[index + offset].Key == word).All(same => same))
            {
                return phrase.Length;
            }
        }

        return 0;
    }

    private static CleanupDeletedRun Allow(IReadOnlySet<string> reusable) => new(true, string.Empty, false, reusable);

    private static CleanupDeletedRun Refuse(string rule) => new(false, rule, false, None);
}
