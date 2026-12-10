// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// The allow-list every mail open link address passes before it leaves the API: an absolute <c>https</c> address without user info
/// and on the default port, whose host is exactly one of the hosts below (case-insensitive, no suffix or sub-domain match, so a
/// look-alike host such as <c>mail.google.com.evil.example</c> never passes). A webmail host of <see cref="KnownWebmails"/> must be
/// listed here on purpose; <c>KnownWebmailsTests</c> fails otherwise.
/// </summary>
public static class MailOpenLinkAllowList
{
    private const string GmxNetHost = "www.gmx.net";
    private const string GmxChHost = "www.gmx.ch";
    private const string WebDeHost = "web.de";
    private const string ICloudHost = "www.icloud.com";
    private const string HostpointHost = "office.hostpoint.ch";

    private static readonly HashSet<string> Hosts = new(StringComparer.OrdinalIgnoreCase)
    {
        MailOpenLinkDefaults.GmailWebHost,
        MailOpenLinkDefaults.OutlookPersonalWebHost,
        MailOpenLinkDefaults.OutlookWorkWebHost,
        GmxNetHost,
        GmxChHost,
        WebDeHost,
        ICloudHost,
        HostpointHost,
    };

    public static bool IsAllowed(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps
        && uri.UserInfo.Length == 0
        && uri.IsDefaultPort
        && Hosts.Contains(uri.Host);
}
