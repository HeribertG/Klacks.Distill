// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Services.Speech;

/// <summary>
/// Checks one alignment of a recognised and a cleaned text against the rules of <see cref="SpeechCleanupGuard"/>. The changes are
/// taken gap by gap (the stretches between two matched tokens): first at most one merge or split of the same letters per gap, then
/// the replacements by a term of the name list, and what is left of the recognised side counts as dropped, what is left of the cleaned
/// side as added.
/// </summary>
/// <param name="raw">The recognised tokens</param>
/// <param name="output">The cleaned tokens</param>
/// <param name="glossary">The one-word terms of the name list, in lower case</param>
internal sealed class CleanupComparison(IReadOnlyList<CleanupToken> raw, IReadOnlyList<CleanupToken> output, IReadOnlySet<string> glossary)
{
    private readonly bool _short = raw.Count <= SpeechCleanupLimits.ShortTextMaxTokens;
    private readonly string[] _rawLetters = raw.Select(CleanupTokenRules.LettersOf).ToArray();
    private readonly string[] _outputLetters = output.Select(CleanupTokenRules.LettersOf).ToArray();
    private readonly Dictionary<string, string> _codes = new(StringComparer.Ordinal);

    public IReadOnlyList<string> RawKeys { get; } = raw.Select(CleanupTokenRules.KeyOf).ToArray();

    public IReadOnlyList<string> OutputKeys { get; } = output.Select(CleanupTokenRules.KeyOf).ToArray();

    public SpeechCleanupVerdict Check(List<CleanupAlignmentStep> steps)
    {
        var replaced = 0;
        var deleted = new List<int>();
        var pending = new List<int>();
        foreach (var (dropped, added) in Gaps(steps))
        {
            if (dropped.Count > 0 && added.Count > 0 && FindMerge(dropped, added) is { } merge)
            {
                if (_short)
                {
                    return SpeechCleanupVerdict.Refuse(SpeechCleanupRules.ShortText);
                }

                dropped.RemoveRange(merge.From, merge.To - merge.From);
                added.RemoveRange(merge.Start, merge.End - merge.Start);
            }

            foreach (var index in added.ToList())
            {
                var candidate = dropped.Where(at => !CleanupTokenRules.IsFiller(raw[at])).Reverse().Cast<int?>()
                    .FirstOrDefault(at => Sounds(raw[at!.Value], output[index]));
                if (candidate is not { } best)
                {
                    pending.Add(index);
                    continue;
                }

                if (CleanupTokenRules.IsProtected(raw[best]) || CleanupTokenRules.IsProtected(output[index]))
                {
                    return SpeechCleanupVerdict.Refuse(SpeechCleanupRules.NarrowReplacement);
                }

                if (_short)
                {
                    return SpeechCleanupVerdict.Refuse(SpeechCleanupRules.ShortText);
                }

                replaced++;
                dropped.Remove(best);
                added.Remove(index);
            }

            deleted.AddRange(dropped);
        }

        return Finish(steps, deleted, pending, replaced);
    }

    private SpeechCleanupVerdict Finish(List<CleanupAlignmentStep> steps, List<int> deleted, List<int> pending, int replaced)
    {
        deleted.Sort();
        var deletedSet = deleted.ToHashSet();
        var matchedOutput = steps.Where(step => step.Operation == CleanupAlignmentOperation.Match)
            .ToDictionary(step => step.Recognised, step => step.Cleaned);
        var reusableAfter = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var run in Runs(deleted))
        {
            var keptAfter = Enumerable.Range(run[^1] + 1, raw.Count - run[^1] - 1).Any(index => !deletedSet.Contains(index));
            var judged = CleanupDeletedRun.Judge(raw, run, keptAfter);
            if (!judged.Allowed)
            {
                return SpeechCleanupVerdict.Refuse(judged.Rule);
            }

            if (_short && !judged.FillersOnly)
            {
                return SpeechCleanupVerdict.Refuse(SpeechCleanupRules.ShortText);
            }

            if (judged.Reusable.Count == 0)
            {
                continue;
            }

            var next = Enumerable.Range(run[^1] + 1, raw.Count - run[^1] - 1).Cast<int?>().FirstOrDefault(index => !deletedSet.Contains(index!.Value));
            if (next is { } kept && matchedOutput.TryGetValue(kept, out var anchor))
            {
                foreach (var word in judged.Reusable)
                {
                    reusableAfter.TryAdd(word, anchor);
                }
            }
        }

        var moved = 0;
        foreach (var index in pending)
        {
            var token = output[index];
            if (!CleanupTokenRules.IsProtected(token) && reusableAfter.TryGetValue(token.Key, out var anchor) && index > anchor)
            {
                moved++;
                continue;
            }

            return SpeechCleanupVerdict.Refuse(SpeechCleanupRules.NothingAdded);
        }

        var limit = Math.Max(SpeechCleanupLimits.MinReplacedAllowed, (int)(raw.Count * SpeechCleanupLimits.MaxReplacedShare));
        if (replaced > limit)
        {
            return SpeechCleanupVerdict.Refuse(SpeechCleanupRules.NarrowReplacement);
        }

        var contentWords = raw.Count(token => !CleanupTokenRules.IsFiller(token));
        var lost = deleted.Count(index => !CleanupTokenRules.IsFiller(raw[index])) - moved;
        return lost > contentWords * SpeechCleanupLimits.MaxDeletedShare
            ? SpeechCleanupVerdict.Refuse(SpeechCleanupRules.HalfKept)
            : SpeechCleanupVerdict.Accept;
    }

    private static List<(List<int> Dropped, List<int> Added)> Gaps(List<CleanupAlignmentStep> steps)
    {
        var gaps = new List<(List<int>, List<int>)>();
        var dropped = new List<int>();
        var added = new List<int>();
        foreach (var step in steps)
        {
            switch (step.Operation)
            {
                case CleanupAlignmentOperation.Match:
                    if (dropped.Count > 0 || added.Count > 0)
                    {
                        gaps.Add((dropped, added));
                    }

                    dropped = [];
                    added = [];
                    break;
                case CleanupAlignmentOperation.Delete:
                    dropped.Add(step.Recognised);
                    break;
                default:
                    added.Add(step.Cleaned);
                    break;
            }
        }

        if (dropped.Count > 0 || added.Count > 0)
        {
            gaps.Add((dropped, added));
        }

        return gaps;
    }

    private static List<List<int>> Runs(List<int> sorted)
    {
        var runs = new List<List<int>>();
        foreach (var index in sorted)
        {
            if (runs.Count > 0 && index == runs[^1][^1] + 1)
            {
                runs[^1].Add(index);
            }
            else
            {
                runs.Add([index]);
            }
        }

        return runs;
    }

    private (int From, int To, int Start, int End)? FindMerge(List<int> dropped, List<int> added)
    {
        var addedOffsets = new int[added.Count + 1];
        var addedLetters = new StringBuilder();
        for (var index = 0; index < added.Count; index++)
        {
            addedLetters.Append(_outputLetters[added[index]]);
            addedOffsets[index + 1] = addedLetters.Length;
        }

        var joinedAdded = addedLetters.ToString();
        for (var from = 0; from < dropped.Count; from++)
        {
            var droppedLetters = new StringBuilder();
            for (var to = from + 1; to <= dropped.Count; to++)
            {
                droppedLetters.Append(_rawLetters[dropped[to - 1]]);
                var droppedText = droppedLetters.ToString();
                var length = droppedText.Length;
                for (var start = 0; start < added.Count; start++)
                {
                    var end = Array.BinarySearch(addedOffsets, start + 1, added.Count - start, addedOffsets[start] + length);
                    if (end < 0 || (to - from <= 1 && end - start <= 1)
                        || string.CompareOrdinal(droppedText, 0, joinedAdded, addedOffsets[start], length) != 0)
                    {
                        continue;
                    }

                    if (dropped.Skip(from).Take(to - from).Any(index => CleanupTokenRules.IsProtected(raw[index]))
                        || added.Skip(start).Take(end - start).Any(index => CleanupTokenRules.IsProtected(output[index])))
                    {
                        continue;
                    }

                    return (from, to, start, end);
                }
            }
        }

        return null;
    }

    private bool Sounds(CleanupToken recognised, CleanupToken cleaned)
    {
        if (!glossary.Contains(cleaned.Key))
        {
            return false;
        }

        var before = CodeOf(recognised.Key);
        var after = CodeOf(cleaned.Key);
        return before == after || ColognePhonetic.Distance(before, after) <= SpeechCleanupLimits.MaxPhoneticDistance;
    }

    private string CodeOf(string key)
    {
        if (!_codes.TryGetValue(key, out var code))
        {
            code = ColognePhonetic.Encode(key);
            _codes[key] = code;
        }

        return code;
    }
}
