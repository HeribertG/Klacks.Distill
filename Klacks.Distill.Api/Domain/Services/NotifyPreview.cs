// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// The preview of a message for a source without AI (design Amendment A): the start of the text, as a messenger shows it in its chat
/// list. Format characters are removed first like in a name (<see cref="TextSanitizer.RemoveFormatCharacters"/>: bidirectional
/// controls, zero-width space, word joiner, byte order mark, tag characters; the zero-width non-joiner and joiner stay). Every run of
/// white space and control characters (C0 and C1) becomes one space, the result is trimmed and, when longer than
/// <see cref="FieldLimits.NotifyPreviewMaxLength"/>, cut at the last space within the last
/// <see cref="FieldLimits.NotifyPreviewWordWindow"/> characters before the cut (or hard when there is none), never inside a surrogate
/// pair, and ended with an ellipsis; the result including the ellipsis is never longer than the limit. Pure; no model is involved.
/// </summary>
public static class NotifyPreview
{
    public const string Ellipsis = "…";

    private const char Space = ' ';

    public static string Build(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(text.Length);
        foreach (var character in TextSanitizer.RemoveFormatCharacters(text))
        {
            if (char.IsWhiteSpace(character) || char.IsControl(character))
            {
                if (builder.Length > 0 && builder[^1] != Space)
                {
                    builder.Append(Space);
                }
            }
            else
            {
                builder.Append(character);
            }
        }

        var normalised = builder.ToString().Trim();
        if (normalised.Length <= FieldLimits.NotifyPreviewMaxLength)
        {
            return normalised;
        }

        var cut = FieldLimits.NotifyPreviewMaxLength - Ellipsis.Length;
        if (char.IsHighSurrogate(normalised[cut - 1]))
        {
            cut--;
        }

        var windowStart = Math.Max(0, cut - FieldLimits.NotifyPreviewWordWindow);
        var space = normalised.LastIndexOf(Space, cut - 1, cut - windowStart);
        if (space > 0)
        {
            cut = space;
        }

        return normalised[..cut].TrimEnd() + Ellipsis;
    }
}
