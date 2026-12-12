// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Services.Speech;

/// <summary>
/// Aligns the recognised tokens with the cleaned tokens by their longest common subsequence, walked from the back, so that of a
/// repeated word the later one is the one kept. Where neither side matches, the default drops a recognised token first; with
/// <c>preferInsert</c> a cleaned token counts as added first. The guard tries both and takes the first that its rules allow.
/// </summary>
public static class CleanupAlignment
{
    /// <param name="recognised">The comparison keys of the recognised tokens</param>
    /// <param name="cleaned">The comparison keys of the cleaned tokens</param>
    /// <param name="preferInsert">On a tie without a match, count a cleaned token as added before dropping a recognised one</param>
    public static List<CleanupAlignmentStep> FromBack(IReadOnlyList<string> recognised, IReadOnlyList<string> cleaned, bool preferInsert)
    {
        var rows = recognised.Count;
        var columns = cleaned.Count;
        var lengths = new int[rows + 1, columns + 1];
        for (var row = 1; row <= rows; row++)
        {
            for (var column = 1; column <= columns; column++)
            {
                lengths[row, column] = Same(recognised, cleaned, row, column)
                    ? lengths[row - 1, column - 1] + 1
                    : Math.Max(lengths[row - 1, column], lengths[row, column - 1]);
            }
        }

        var steps = new List<CleanupAlignmentStep>();
        var at = rows;
        var to = columns;
        while (at > 0 || to > 0)
        {
            if (at > 0 && to > 0 && Same(recognised, cleaned, at, to) && lengths[at, to] == lengths[at - 1, to - 1] + 1)
            {
                steps.Add(new CleanupAlignmentStep(CleanupAlignmentOperation.Match, at - 1, to - 1));
                at--;
                to--;
            }
            else if (preferInsert && to > 0 && lengths[at, to - 1] == lengths[at, to])
            {
                steps.Add(new CleanupAlignmentStep(CleanupAlignmentOperation.Insert, -1, to - 1));
                to--;
            }
            else if (at > 0 && (to == 0 || lengths[at - 1, to] == lengths[at, to]))
            {
                steps.Add(new CleanupAlignmentStep(CleanupAlignmentOperation.Delete, at - 1, -1));
                at--;
            }
            else
            {
                steps.Add(new CleanupAlignmentStep(CleanupAlignmentOperation.Insert, -1, to - 1));
                to--;
            }
        }

        steps.Reverse();
        return steps;
    }

    private static bool Same(IReadOnlyList<string> recognised, IReadOnlyList<string> cleaned, int row, int column) =>
        string.Equals(recognised[row - 1], cleaned[column - 1], StringComparison.Ordinal);
}
