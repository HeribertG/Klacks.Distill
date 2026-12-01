// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// Webmail start pages for the "open the mailbox in the browser" link. Only entries with a source in
/// <c>docs/mailbox-providers.md</c> (section "Webmail start pages"); a provider without one gets no link. The page opens the mailbox,
/// never a single message: no provider in this table documents a message link. An entry without a domain (Hostpoint) matches every
/// address on its IMAP server, because the customers of a hosting provider use their own domains. The host of every URL must also be in
/// <see cref="Services.MailOpenLinkAllowList"/>.
/// </summary>
public static class KnownWebmails
{
    private const string GmxNetMail = "https://www.gmx.net/mail/";
    private const string GmxChMail = "https://www.gmx.ch/mail/";
    private const string WebDeMail = "https://web.de/email/";
    private const string ICloudMail = "https://www.icloud.com/mail";
    private const string HostpointMail = "https://office.hostpoint.ch/";
    private const string GmxImap = "imap.gmx.net";
    private const string WebDeImap = "imap.web.de";
    private const string ICloudImap = "imap.mail.me.com";
    private const string HostpointImap = "imap.mail.hostpoint.ch";

    public static readonly IReadOnlyList<KnownWebmail> All =
    [
        new("gmx.net", GmxImap, GmxNetMail),
        new("gmx.ch", GmxImap, GmxChMail),
        new("web.de", WebDeImap, WebDeMail),
        new("icloud.com", ICloudImap, ICloudMail),
        new("me.com", ICloudImap, ICloudMail),
        new("mac.com", ICloudImap, ICloudMail),
        new(null, HostpointImap, HostpointMail),
    ];
}
