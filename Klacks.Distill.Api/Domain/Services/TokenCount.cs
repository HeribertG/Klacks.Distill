// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// Adds token counts, which a provider reports and which are therefore untrusted numbers: a negative count counts as 0, the sum is
/// taken in 64 bits and capped at <see cref="int.MaxValue"/>. So a broken or hostile answer can never lower the day's usage (and reopen
/// the daily budget) nor overflow it.
/// </summary>
public static class TokenCount
{
    /// <param name="counts">The counts to add</param>
    public static int Sum(params int[] counts)
    {
        long total = 0;
        foreach (var count in counts)
        {
            total += Math.Max(0, count);
        }

        return (int)Math.Min(int.MaxValue, total);
    }
}
