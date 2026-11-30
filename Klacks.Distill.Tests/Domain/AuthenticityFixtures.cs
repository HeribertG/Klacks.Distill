// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Tests.Domain;

/// <summary>
/// Raw header sets of the documented forms (design 3.1 and D3): a Gmail-style field with an authserv-id and a Microsoft-style field
/// without one, genuine and forged. The test-only provider rows match them. No line comes from a real mailbox.
/// </summary>
internal static class AuthenticityFixtures
{
    internal const string GmailHost = "imap.gmail.com";
    internal const string GmailId = "mx.google.com";
    internal const string MicrosoftHost = "outlook.office365.com";
    internal const string MicrosoftArcId = "mx.microsoft.com";
    internal const string MicrosoftFailReason = "000";
    internal const string NotificationSender = "notifications@github.com";
    internal const string OtherGitHubSender = "noreply@github.com";

    internal static readonly string[] Envelope =
    [
        "To: me@example.org",
        "Subject: Re: [owner/repo] Fix the build (#1)",
        "Date: Sat, 28 Nov 2026 08:00:00 +0000",
        "Message-ID: <owner/repo/pull/1/c1@github.com>",
        "List-Id: owner/repo <repo.owner.github.com>",
        "Content-Type: text/plain",
    ];

    internal static readonly string[] GmailPass =
    [
        "Authentication-Results: mx.google.com;",
        "       dkim=pass header.i=@github.com header.s=pf2023 header.b=AbCdEf12;",
        "       spf=pass (google.com: domain of noreply@github.com designates 192.0.2.10 as permitted sender) smtp.mailfrom=noreply@github.com;",
        "       dmarc=pass (p=QUARANTINE sp=REJECT dis=NONE) header.from=github.com",
    ];

    internal static readonly string[] GmailForged =
    [
        "Authentication-Results: mx.google.com;",
        "       spf=fail (google.com: domain of x@evil.example does not designate 198.51.100.7 as permitted sender) smtp.mailfrom=x@evil.example;",
        "       dmarc=fail (p=QUARANTINE sp=REJECT dis=QUARANTINE) header.from=github.com",
    ];

    internal static readonly string[] MicrosoftPass =
    [
        "Authentication-Results: spf=pass (sender IP is 192.0.2.10)",
        " smtp.mailfrom=github.com; dkim=pass (signature was verified)",
        " header.d=github.com;dmarc=pass action=none header.from=github.com;compauth=pass",
        " reason=100",
    ];

    internal static readonly string[] MicrosoftForged =
    [
        "Authentication-Results: spf=fail (sender IP is 198.51.100.7)",
        " smtp.mailfrom=evil.example; dkim=none (message not signed)",
        " header.d=none;dmarc=fail action=quarantine header.from=github.com;compauth=fail",
        " reason=000",
    ];

    internal static readonly string[] GmailArcOwn = ["ARC-Authentication-Results: i=1; mx.google.com; dkim=pass header.i=@github.com"];

    internal static string[] GmailPassFor(string domain) =>
    [
        "Authentication-Results: mx.google.com;",
        $"       dkim=pass header.i=@{domain} header.s=sel1 header.b=AbCdEf12;",
        $"       spf=pass (google.com: domain of noreply@{domain} designates 192.0.2.10 as permitted sender) smtp.mailfrom=noreply@{domain};",
        $"       dmarc=pass (p=REJECT sp=REJECT dis=NONE) header.from={domain}",
    ];

    internal static string[] GmailForgedFor(string domain) =>
    [
        "Authentication-Results: mx.google.com;",
        "       spf=fail (google.com: domain of x@evil.example does not designate 198.51.100.7 as permitted sender) smtp.mailfrom=x@evil.example;",
        $"       dmarc=fail (p=REJECT sp=REJECT dis=REJECT) header.from={domain}",
    ];

    internal static string[] Mail(string from, params string[][] headerBlocks) =>
        [.. headerBlocks.SelectMany(block => block), $"From: {from}", .. Envelope];
}
