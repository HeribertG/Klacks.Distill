// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Services;
using MimeKit.Text;

namespace Klacks.Distill.Api.Infrastructure.Mastodon;

/// <summary>
/// Turns the sanitised HTML of a Mastodon status into plain text. The input is cut at <see cref="MastodonDefaults.MaxHtmlChars"/>
/// characters before it is parsed. A <c>br</c> becomes a line break and the end of a <c>p</c> a blank line; script, style and every
/// <c>span</c> whose class names <c>invisible</c> (the hidden scheme and tail of a link) are skipped together with what they hold;
/// the text of a link stays, character references are decoded and no tag is ever kept. The result is cleaned and cut at
/// <see cref="MastodonDefaults.MaxBodyChars"/> characters.
/// </summary>
internal static class MastodonHtmlText
{
    private const string LineBreak = "\n";
    private const string ParagraphBreak = "\n\n";
    private const string HiddenClass = "invisible";

    private static readonly char[] ClassSeparators = [' ', '\t', '\n', '\r', '\f'];

    internal static string ToPlainText(string? html)
    {
        if (string.IsNullOrEmpty(html))
        {
            return string.Empty;
        }

        var limited = html.Length > MastodonDefaults.MaxHtmlChars ? html[..MastodonDefaults.MaxHtmlChars] : html;
        var builder = new StringBuilder();
        var openSpans = new Stack<bool>();
        var hiddenSpans = 0;
        var skippedBlocks = 0;
        var tokenizer = new HtmlTokenizer(new StringReader(limited)) { DecodeCharacterReferences = true };

        while (tokenizer.ReadNextToken(out var token))
        {
            switch (token)
            {
                case HtmlTagToken { Id: HtmlTagId.Script or HtmlTagId.Style } skipped:
                    if (!skipped.IsEmptyElement)
                    {
                        skippedBlocks = skipped.IsEndTag ? Math.Max(0, skippedBlocks - 1) : skippedBlocks + 1;
                    }

                    break;
                case HtmlTagToken { Id: HtmlTagId.Span } span:
                    hiddenSpans += TrackSpan(span, openSpans);
                    break;
                case HtmlTagToken tag when skippedBlocks == 0 && hiddenSpans == 0:
                    AppendBreak(tag, builder);
                    break;
                case HtmlDataToken data when skippedBlocks == 0 && hiddenSpans == 0:
                    builder.Append(data.Data);
                    break;
            }
        }

        return TextSanitizer.Clean(builder.ToString(), MastodonDefaults.MaxBodyChars, allowLineBreaks: true).Trim();
    }

    private static int TrackSpan(HtmlTagToken span, Stack<bool> openSpans)
    {
        if (span.IsEmptyElement)
        {
            return 0;
        }

        if (!span.IsEndTag)
        {
            var hidden = IsHidden(span);
            openSpans.Push(hidden);
            return hidden ? 1 : 0;
        }

        return openSpans.Count > 0 && openSpans.Pop() ? -1 : 0;
    }

    private static void AppendBreak(HtmlTagToken tag, StringBuilder builder)
    {
        if (tag.Id == HtmlTagId.Br && !tag.IsEndTag)
        {
            builder.Append(LineBreak);
        }
        else if (tag.Id == HtmlTagId.P && tag.IsEndTag)
        {
            builder.Append(ParagraphBreak);
        }
    }

    private static bool IsHidden(HtmlTagToken span) =>
        span.Attributes
            .Where(attribute => attribute.Id == HtmlAttributeId.Class)
            .Select(attribute => attribute.Value ?? string.Empty)
            .Any(value => value.Split(ClassSeparators, StringSplitOptions.RemoveEmptyEntries).Contains(HiddenClass, StringComparer.Ordinal));
}
