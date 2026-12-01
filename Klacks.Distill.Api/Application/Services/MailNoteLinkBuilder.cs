// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// The open link of a mail note, pure and without network. A Microsoft mailbox with open links enabled and a stored Message-ID gets
/// an exact link resolved on request (the route asks Microsoft at click time). A mailbox on Google's IMAP server gets a Gmail search
/// <c>in:anywhere rfc822msgid:&lt;id&gt;</c> in the account given by <c>authuser</c> when the id fits the Gmail alphabet, otherwise the
/// Gmail start page of that account. A mailbox whose address domain and server both match <see cref="KnownWebmails"/> exactly gets
/// that webmail start page. Everything else, and an address with white space, control characters or not exactly one "@", gets null.
/// Every variable part is percent-encoded into a fixed format, so no input adds a path, a query or a fragment, and the finished
/// address must pass <see cref="MailOpenLinkAllowList"/> before it is returned. Whether a note may offer this link at all is decided
/// by <see cref="NoteLinkResolver"/>, not here.
/// </summary>
public sealed class MailNoteLinkBuilder : INoteLinkBuilder
{
    private const string GmailSearchFormat =
        "https://mail.google.com/mail/u/?authuser={0}#search/in%3Aanywhere%20rfc822msgid%3A{1}";
    private const string GmailMailboxFormat = "https://mail.google.com/mail/u/?authuser={0}";
    private const char DomainSeparator = '@';

    public SourceKind Kind => SourceKind.Imap;

    public string? Build(NoteLinkSource source) => Link(source)?.Url;

    public NoteOpenLink? Link(NoteLinkSource source)
    {
        var messageId = InternetMessageIdRule.Normalize(source.InternetMessageId);
        if (source.AuthKind == SourceAuthKind.MicrosoftOAuth)
        {
            return source.OpenLinkState == MailOpenLinkState.Enabled && messageId is not null ? NoteOpenLink.OnRequest() : null;
        }

        if (source.AuthKind != SourceAuthKind.Password
            || string.IsNullOrWhiteSpace(source.MailHost)
            || !IsPlainAddress(source.MailboxAddress))
        {
            return null;
        }

        var address = source.MailboxAddress!;
        var host = source.MailHost.Trim();
        var link = string.Equals(host, MailOpenLinkDefaults.GmailImapHost, StringComparison.OrdinalIgnoreCase)
            ? GmailLink(address, messageId)
            : WebmailLink(address, host);
        return link is not null && MailOpenLinkAllowList.IsAllowed(link.Url) ? link : null;
    }

    private static NoteOpenLink? WebmailLink(string address, string host)
    {
        var domain = address[(address.IndexOf(DomainSeparator) + 1)..];
        var webmail = KnownWebmails.All.FirstOrDefault(entry =>
            (entry.Domain is null || string.Equals(entry.Domain, domain, StringComparison.OrdinalIgnoreCase))
            && string.Equals(entry.ImapHost, host, StringComparison.OrdinalIgnoreCase));
        return webmail is null ? null : NoteOpenLink.Direct(NoteOpenLinkKind.Mailbox, webmail.Url);
    }

    private static NoteOpenLink GmailLink(string address, string? messageId)
    {
        var account = Uri.EscapeDataString(address);
        if (messageId is not null && InternetMessageIdRule.IsGmailSearchSafe(messageId))
        {
            var id = Uri.EscapeDataString(InternetMessageIdRule.WithoutBrackets(messageId));
            return NoteOpenLink.Direct(NoteOpenLinkKind.Search, string.Format(CultureInfo.InvariantCulture, GmailSearchFormat, account, id));
        }

        return NoteOpenLink.Direct(NoteOpenLinkKind.Mailbox, string.Format(CultureInfo.InvariantCulture, GmailMailboxFormat, account));
    }

    private static bool IsPlainAddress(string? address) =>
        !string.IsNullOrEmpty(address)
        && address.Count(character => character == DomainSeparator) == 1
        && address[0] != DomainSeparator
        && address[^1] != DomainSeparator
        && !address.Any(character => char.IsWhiteSpace(character) || char.IsControl(character));
}
