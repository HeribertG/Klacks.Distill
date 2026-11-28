// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// Fixed values of the mail open links: the IMAP server that marks a Google mailbox (also Google Workspace), the Gmail web host and
/// the longest <c>Retry-After</c> the open-link route hands on to the browser.
/// </summary>
public static class MailOpenLinkDefaults
{
    public const string GmailImapHost = "imap.gmail.com";
    public const string GmailWebHost = "mail.google.com";
    public const int MaxRetryAfterSeconds = 3600;
}
