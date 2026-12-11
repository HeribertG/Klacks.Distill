// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.RegularExpressions;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Accepts the briefing sentence of the distiller's answer or drops it; it never repairs or cuts it, and it never fails the note: a
/// dropped sentence only means the briefing falls back to the topic. Dropped are an empty or over-long text, a text with a line break,
/// a link, an address or anything that looks like a domain, also in full-width letters (a secretary sentence needs none, and one
/// in it would come from the message) and a text without any letter. Format
/// characters (bidirectional controls and the like) and control characters are removed like in a name.
/// </summary>
internal static partial class BriefingSentenceRule
{
    private static readonly char[] LineBreaks = ['\n', '\r', '\u0085', '\u2028', '\u2029'];
    private const char IdeographicFullStop = '\u3002';
    private const char HalfwidthIdeographicFullStop = '\uFF61';
    private const string ZeroWidthNonJoiner = "\u200C";
    private const string ZeroWidthJoiner = "\u200D";
    private static readonly string[] LinkMarks = ["://", "www.", "@", "mailto:", "hxxp"];

    /// <param name="raw">The value of the field as the model wrote it; may be null</param>
    /// <returns>The cleaned sentence, or null when it is dropped</returns>
    internal static string? Accept(string? raw)
    {
        var text = raw?.Trim();
        if (string.IsNullOrEmpty(text) || text.Length > FieldLimits.BriefingLength || text.IndexOfAny(LineBreaks) >= 0)
        {
            return null;
        }

        var cleaned = TextSanitizer.CleanName(text, FieldLimits.BriefingLength);
        var folded = cleaned.Normalize(NormalizationForm.FormKC).Replace(IdeographicFullStop, '.').Replace(HalfwidthIdeographicFullStop, '.')
            .Replace(ZeroWidthNonJoiner, string.Empty).Replace(ZeroWidthJoiner, string.Empty);
        if (LinkMarks.Any(mark => folded.Contains(mark, StringComparison.OrdinalIgnoreCase)) || DomainLike().IsMatch(folded)
            || PhoneLink().IsMatch(folded))
        {
            return null;
        }

        return cleaned.Any(char.IsLetter) ? cleaned : null;
    }

    [GeneratedRegex(@"[\p{L}\p{N}-]\.[\p{L}]{2,}(?![\p{L}\p{N}])", RegexOptions.CultureInvariant)]
    private static partial Regex DomainLike();

    [GeneratedRegex(@"(?<![\p{L}\p{N}])tel:", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex PhoneLink();
}
