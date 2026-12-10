// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// Fixed values of the mail open links: the IMAP server that marks a Google mailbox (also Google Workspace), the Gmail web host and
/// the longest <c>Retry-After</c> the open-link route hands on to the browser, and the limits of the per-account Graph lookup gate
/// (lookups per rolling window, the window, and the wait after a throttle without a <c>Retry-After</c>). The two Outlook on the web
/// start pages (they open at the inbox) are what a Microsoft mailbox note opens when the owner said "do not ask again" for the open
/// links: the personal one for an address of Microsoft's consumer domains, the work one for every other address.
/// </summary>
public static class MailOpenLinkDefaults
{
    public const string GmailImapHost = "imap.gmail.com";
    public const string GmailWebHost = "mail.google.com";
    public const string OutlookPersonalWebHost = "outlook.live.com";
    public const string OutlookWorkWebHost = "outlook.office.com";
    public const string OutlookPersonalInboxUrl = "https://outlook.live.com/mail/0/";
    public const string OutlookWorkInboxUrl = "https://outlook.office.com/mail/";
    public const int MaxRetryAfterSeconds = 3600;
    public const int MaxLookupsPerMinute = 20;
    public const int LookupWindowSeconds = 60;
    public const int DefaultThrottleSeconds = 60;
}
