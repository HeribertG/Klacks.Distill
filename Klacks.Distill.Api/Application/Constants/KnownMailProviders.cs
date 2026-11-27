// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// Built-in table of well-known mail providers for the server proposal. Only the IMAP server with implicit TLS on port 993; no
/// network lookup is made. Microsoft consumer domains are not listed: they lead to the Microsoft sign-in. Every entry and its source
/// is recorded in <c>docs/mailbox-providers.md</c>; a provider that could not be checked against its own documentation is not listed.
/// </summary>
public static class KnownMailProviders
{
    public static readonly IReadOnlyList<KnownMailProvider> All =
    [
        new("Gmail", ["gmail.com", "googlemail.com"], "imap.gmail.com", MailboxProposalDefaults.ImapTlsPort, true),
        new("Yahoo Mail", ["yahoo.com", "yahoo.co.uk", "yahoo.fr"], "imap.mail.yahoo.com", MailboxProposalDefaults.ImapTlsPort, true),
        new("iCloud Mail", ["icloud.com", "me.com", "mac.com"], "imap.mail.me.com", MailboxProposalDefaults.ImapTlsPort, true),
        new("GMX", ["gmx.net", "gmx.de", "gmx.ch", "gmx.at"], "imap.gmx.net", MailboxProposalDefaults.ImapTlsPort, false),
        new("WEB.DE", ["web.de"], "imap.web.de", MailboxProposalDefaults.ImapTlsPort, false),
        new("Bluewin", ["bluewin.ch"], "imaps.bluewin.ch", MailboxProposalDefaults.ImapTlsPort, false),
        new("Telekom Mail", ["t-online.de", "magenta.de"], "secureimap.t-online.de", MailboxProposalDefaults.ImapTlsPort, true),
        new(
            "Posteo",
            ["posteo.de", "posteo.net", "posteo.ch", "posteo.at", "posteo.eu", "posteo.org", "posteo.com", "posteo.co.uk", "posteo.uk"],
            "posteo.de",
            MailboxProposalDefaults.ImapTlsPort,
            true),
        new("mailbox.org", ["mailbox.org"], "imap.mailbox.org", MailboxProposalDefaults.ImapTlsPort, false),
    ];
}
