// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using MimeKit;
using MimeKit.Text;

namespace Klacks.Distill.Api.Infrastructure.Mail;

/// <summary>
/// Turns a parsed MIME message into the uniform source message. The body exists only in memory.
/// </summary>
internal static class ImapMessageMapper
{
    private const char ExternalIdSeparator = ':';
    private const char WordSeparator = ' ';

    internal static SourceMessage Map(MimeMessage message, long uidValidity, uint uid)
    {
        var sender = message.From.Mailboxes.FirstOrDefault();
        var address = sender?.Address ?? string.Empty;
        var platform = PlatformDetector.Detect(address);

        return new SourceMessage(
            uid,
            $"{uidValidity}{ExternalIdSeparator}{uid}",
            sender?.Name ?? string.Empty,
            address,
            message.Subject ?? string.Empty,
            message.Date.UtcDateTime,
            ExtractText(message),
            platform == MessagePlatform.Mail && BulkMailDetector.IsBulk(message.Headers),
            platform);
    }

    private static string ExtractText(MimeMessage message)
    {
        var text = message.TextBody ?? HtmlToText(message.HtmlBody ?? string.Empty);
        text = text.Trim();
        return text.Length > ImapDefaults.MaxBodyChars ? text[..ImapDefaults.MaxBodyChars] : text;
    }

    private static string HtmlToText(string html)
    {
        var builder = new StringBuilder();
        var tokenizer = new HtmlTokenizer(new StringReader(html)) { DecodeCharacterReferences = true };
        var hiddenDepth = 0;

        while (tokenizer.ReadNextToken(out var token))
        {
            if (token is HtmlTagToken { Id: HtmlTagId.Script or HtmlTagId.Style } tag)
            {
                if (!tag.IsEmptyElement)
                {
                    hiddenDepth = tag.IsEndTag ? Math.Max(0, hiddenDepth - 1) : hiddenDepth + 1;
                }

                continue;
            }

            if (hiddenDepth <= 0 && token.Kind == HtmlTokenKind.Data && token is HtmlDataToken data)
            {
                builder.Append(data.Data).Append(WordSeparator);
            }
        }

        return builder.ToString();
    }
}
