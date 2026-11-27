// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Splits the search text of a list query into its words: trimmed, split on white space, empty parts dropped. A missing or
/// blank text gives no word, which means no search filter.
/// </summary>
public static class SearchTerms
{
    public static IReadOnlyList<string> Split(string? search) =>
        string.IsNullOrWhiteSpace(search) ? [] : search.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
}
