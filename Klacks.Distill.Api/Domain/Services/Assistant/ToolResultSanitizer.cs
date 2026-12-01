// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Neutralizes the tool-result delimiters inside content that is about to be placed between those delimiters, so a note text, a
/// sender name or a subject cannot close its own frame and continue with forged results or forged instructions. Applied to every
/// result, not only the untrusted ones. Ported from Klacks.Api.
/// @param text - Raw tool-result or skill-name text that is about to be embedded in a block
/// </summary>

using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Domain.Services.Assistant;

public static class ToolResultSanitizer
{
    private static readonly string[] Delimiters =
    [
        ToolResultMarkers.BlockFooter,
        ToolResultMarkers.BlockHeader,
        ToolResultMarkers.ResultClose,
        ToolResultMarkers.ResultOpenPrefix,
    ];

    public static string EscapeDelimiters(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return text ?? string.Empty;
        }

        var result = text;
        foreach (var delimiter in Delimiters)
        {
            result = result.Replace(delimiter, ToolResultMarkers.EscapedMarkerReplacement, StringComparison.OrdinalIgnoreCase);
        }

        return result;
    }
}
