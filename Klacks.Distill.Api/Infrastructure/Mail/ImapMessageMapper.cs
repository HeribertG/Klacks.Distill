// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using MimeKit;
using MimeKit.Text;

namespace Klacks.Distill.Api.Infrastructure.Mail;

/// <summary>
/// Turns a parsed MIME message into the uniform source message. The body exists only in memory. The Message-ID comes from the
/// message already fetched, normalised by <see cref="InternetMessageIdRule"/>; a mail with no or with several Message-ID headers has
/// none, so no id is ever guessed.
/// </summary>
internal static class ImapMessageMapper
{
    private const char WordSeparator = ' ';

    internal static SourceMessage Map(MimeMessage message, long uidValidity, uint uid)
    {
        var sender = message.From.Mailboxes.FirstOrDefault();
        var address = sender?.Address ?? string.Empty;
        var platform = PlatformDetector.Detect(message.From.Mailboxes.Select(mailbox => mailbox.Address ?? string.Empty).ToList());

        return new SourceMessage(
            uid,
            ExternalMessageId.Build(uidValidity, uid),
            sender?.Name ?? string.Empty,
            address,
            message.Subject ?? string.Empty,
            message.Date.UtcDateTime,
            ExtractText(message),
            platform == MessagePlatform.Mail && BulkMailDetector.IsBulk(message.Headers),
            platform,
            InternetMessageId: MessageIdOf(message),
            Authentication: MailAuthenticationFactsReader.Read(message.Headers));
    }

    private static string? MessageIdOf(MimeMessage message) =>
        message.Headers.Count(header => header.Id == HeaderId.MessageId) == 1
            ? InternetMessageIdRule.Normalize(message.MessageId)
            : null;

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
