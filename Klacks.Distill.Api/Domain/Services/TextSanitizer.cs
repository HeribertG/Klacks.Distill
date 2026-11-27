// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// Makes text from a mail or from the LLM safe to store and to put into a prompt: control characters (NUL included)
/// are removed, lone surrogates become the replacement character, and the result is cut to a maximum length without
/// splitting a surrogate pair or a text element. In single-line mode every line break becomes one space.
/// </summary>
public static class TextSanitizer
{
    private const char ReplacementCharacter = (char)0xFFFD;
    private const char Space = ' ';
    private const char LineSeparator = (char)0x2028;
    private const char ParagraphSeparator = (char)0x2029;
    private const int ZeroWidthNonJoiner = 0x200C;
    private const int ZeroWidthJoiner = 0x200D;

    /// <summary>
    /// Returns the cleaned text, at most <paramref name="maxLength"/> UTF-16 units long; null becomes an empty string.
    /// </summary>
    /// <param name="text">Text from a mail or from the LLM</param>
    /// <param name="maxLength">Maximum length of the result in UTF-16 units</param>
    /// <param name="allowLineBreaks">True keeps tab, line feed and carriage return; false turns every line break into one space</param>
    public static string Clean(string? text, int maxLength, bool allowLineBreaks)
    {
        if (string.IsNullOrEmpty(text) || maxLength <= 0)
        {
            return string.Empty;
        }

        var builder = new StringBuilder(Math.Min(text.Length, maxLength + 1));
        for (var index = 0; index < text.Length; index++)
        {
            var character = text[index];
            if (char.IsHighSurrogate(character) && index + 1 < text.Length && char.IsLowSurrogate(text[index + 1]))
            {
                builder.Append(character).Append(text[++index]);
            }
            else if (char.IsSurrogate(character))
            {
                builder.Append(ReplacementCharacter);
            }
            else if (IsLineBreakLike(character))
            {
                AppendLineBreak(builder, character, allowLineBreaks);
            }
            else if (!char.IsControl(character))
            {
                builder.Append(character);
            }
        }

        return Truncate(builder.ToString(), maxLength);
    }

    /// <summary>
    /// Cleans a name taken from an untrusted source (a Slack user, channel or workspace name) for display and for a prompt: in addition
    /// to <see cref="Clean"/> in single-line mode, every format character (Unicode category Cf: the bidirectional overrides,
    /// embeddings, isolates and marks, the zero-width space, the word joiner, the byte order mark, tag characters) is removed, then
    /// the result is trimmed. Letters of every script are kept, and so are the zero-width non-joiner and joiner, which belong to the
    /// correct spelling of Persian and several Indic names and to emoji sequences.
    /// </summary>
    /// <param name="text">The name as received</param>
    /// <param name="maxLength">Maximum length of the result in UTF-16 units</param>
    public static string CleanName(string? text, int maxLength)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        return Clean(RemoveFormatCharacters(text), maxLength, allowLineBreaks: false).Trim();
    }

    /// <summary>
    /// Removes every format character (Unicode category Cf) except the zero-width non-joiner and joiner: the bidirectional controls,
    /// the zero-width space, the word joiner, the byte order mark and the tag characters. The one routine behind
    /// <see cref="CleanName"/> and <see cref="NotifyPreview.Build"/>.
    /// </summary>
    /// <param name="text">Untrusted text</param>
    public static string RemoveFormatCharacters(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(text.Length);
        foreach (var rune in text.EnumerateRunes())
        {
            if (Rune.GetUnicodeCategory(rune) != UnicodeCategory.Format || rune.Value is ZeroWidthNonJoiner or ZeroWidthJoiner)
            {
                builder.Append(rune.ToString());
            }
        }

        return builder.ToString();
    }

    private static bool IsLineBreakLike(char character) =>
        character is LineSeparator or ParagraphSeparator || (char.IsControl(character) && char.IsWhiteSpace(character));

    private static void AppendLineBreak(StringBuilder builder, char character, bool allowLineBreaks)
    {
        if (allowLineBreaks)
        {
            if (character is '\t' or '\n' or '\r' or LineSeparator or ParagraphSeparator)
            {
                builder.Append(character);
            }

            return;
        }

        if (builder.Length > 0 && builder[^1] != Space)
        {
            builder.Append(Space);
        }
    }

    private static string Truncate(string value, int maxLength)
    {
        if (value.Length <= maxLength)
        {
            return value;
        }

        var end = 0;
        while (end < value.Length)
        {
            var elementLength = StringInfo.GetNextTextElementLength(value.AsSpan(end));
            if (end + elementLength > maxLength)
            {
                break;
            }

            end += elementLength;
        }

        if (end == 0)
        {
            end = char.IsHighSurrogate(value[maxLength - 1]) ? maxLength - 1 : maxLength;
        }

        return value[..end];
    }
}
