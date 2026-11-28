// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// Fixed values of the mail open links: the IMAP server that marks a Google mailbox (also Google Workspace), the Gmail web host and
/// the longest <c>Retry-After</c> the open-link route hands on to the browser, and the limits of the per-account Graph lookup gate
/// (lookups per rolling window, the window, and the wait after a throttle without a <c>Retry-After</c>).
/// </summary>
public static class MailOpenLinkDefaults
{
    public const string GmailImapHost = "imap.gmail.com";
    public const string GmailWebHost = "mail.google.com";
    public const int MaxRetryAfterSeconds = 3600;
    public const int MaxLookupsPerMinute = 20;
    public const int LookupWindowSeconds = 60;
    public const int DefaultThrottleSeconds = 60;
}
