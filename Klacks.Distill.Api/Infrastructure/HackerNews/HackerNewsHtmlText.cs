// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Services;
using MimeKit.Text;

namespace Klacks.Distill.Api.Infrastructure.HackerNews;

/// <summary>
/// Turns the HTML of a Hacker News comment or title into plain text. The input is cut at <see cref="HackerNewsDefaults.MaxHtmlChars"/>
/// characters before it is parsed. Hacker News separates paragraphs with a bare start tag <c>p</c>, so every <c>p</c> after some text
/// starts a new paragraph (a blank line) and a <c>br</c> a new line; script and style are skipped, every other tag is dropped and its
/// text kept, character references are decoded. The result is cleaned and cut at <see cref="HackerNewsDefaults.MaxBodyChars"/>.
/// The HTML is tokenised, never rendered.
/// </summary>
internal static class HackerNewsHtmlText
{
    private const string ParagraphBreak = "\n\n";
    private const string LineBreak = "\n";

    internal static string ToPlainText(string? html)
    {
        if (string.IsNullOrEmpty(html))
        {
            return string.Empty;
        }

        var limited = html.Length > HackerNewsDefaults.MaxHtmlChars ? html[..HackerNewsDefaults.MaxHtmlChars] : html;
        var builder = new StringBuilder();
        var skippedBlocks = 0;
        var tokenizer = new HtmlTokenizer(new StringReader(limited)) { DecodeCharacterReferences = true };
        while (tokenizer.ReadNextToken(out var token))
        {
            switch (token)
            {
                case HtmlTagToken { Id: HtmlTagId.Script or HtmlTagId.Style } block when !block.IsEmptyElement:
                    skippedBlocks = block.IsEndTag ? Math.Max(0, skippedBlocks - 1) : skippedBlocks + 1;
                    break;
                case HtmlTagToken { Id: HtmlTagId.P, IsEndTag: false } when skippedBlocks == 0 && builder.Length > 0:
                    builder.Append(ParagraphBreak);
                    break;
                case HtmlTagToken { Id: HtmlTagId.Br, IsEndTag: false } when skippedBlocks == 0:
                    builder.Append(LineBreak);
                    break;
                case HtmlDataToken data when skippedBlocks == 0:
                    builder.Append(data.Data);
                    break;
            }
        }

        return TextSanitizer.Clean(builder.ToString(), HackerNewsDefaults.MaxBodyChars, allowLineBreaks: true).Trim();
    }
}
