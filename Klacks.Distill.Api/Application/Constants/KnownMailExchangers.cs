// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// Providers recognised from the mail exchanger records of a domain that is not in <see cref="KnownMailProviders"/>, for mailboxes on
/// an own domain (owner finding F19, 2026-12-10). Only exchanger hosts the provider itself names for its customers' domains are
/// listed, each checked on 2026-12-10 against the provider's own page; every entry and its source is in <c>docs/mailbox-providers.md</c>.
/// Proton Mail is listed as unsupported: its mailboxes are only reachable over IMAP through Proton Mail Bridge on the user's own computer.
/// </summary>
public static class KnownMailExchangers
{
    public static readonly IReadOnlyList<KnownMailExchanger> All =
    [
        new("Hostpoint", ["mx1.mail.hostpoint.ch", "mx2.mail.hostpoint.ch"], [], MailboxProposalKind.Imap, "imap.mail.hostpoint.ch", false),
        new("Microsoft 365", [], [".mail.protection.outlook.com", ".mx.microsoft"], MailboxProposalKind.Microsoft, null, false),
        new("Google Workspace", ["smtp.google.com", "aspmx.l.google.com"], [".aspmx.l.google.com"], MailboxProposalKind.Imap, "imap.gmail.com", true),
        new("iCloud Mail", ["mx01.mail.icloud.com", "mx02.mail.icloud.com"], [], MailboxProposalKind.Imap, "imap.mail.me.com", true),
        new("Zoho Mail", ["mx.zoho.com", "mx2.zoho.com", "mx3.zoho.com"], [], MailboxProposalKind.Imap, "imappro.zoho.com", false),
        new("Infomaniak", ["mta-gw.infomaniak.ch"], [], MailboxProposalKind.Imap, "mail.infomaniak.com", true),
        new("Proton Mail", ["mail.protonmail.ch", "mailsec.protonmail.ch"], [], MailboxProposalKind.Unsupported, null, false),
    ];
}
