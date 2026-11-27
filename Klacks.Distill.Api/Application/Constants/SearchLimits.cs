// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// Bounds of the text search of the list endpoints: the length of the trimmed search text and the number of its words.
/// </summary>
public static class SearchLimits
{
    public const int MaxLength = 100;
    public const int MaxTerms = 5;
}
