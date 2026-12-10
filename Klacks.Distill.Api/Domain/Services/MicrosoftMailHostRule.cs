// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// Tells whether a typed mail server is one of Microsoft's (compared in lower case, without surrounding spaces and a trailing dot), the
/// same list as the web UI's <c>isMicrosoftMailHost</c>. Distill never sends a password to such a server: a Microsoft mailbox signs in
/// through Microsoft.
/// </summary>
public static class MicrosoftMailHostRule
{
    private const char TrailingDot = '.';

    private static readonly string[] Hosts = ["outlook.office365.com", "outlook.office.com", "imap-mail.outlook.com", "smtp.office365.com"];

    private static readonly string[] DomainSuffixes = [".outlook.com", ".office365.com"];

    public static bool IsMicrosoftHost(string host)
    {
        var name = host.Trim().ToLowerInvariant().TrimEnd(TrailingDot);
        return Hosts.Contains(name, StringComparer.Ordinal) || DomainSuffixes.Any(suffix => name.EndsWith(suffix, StringComparison.Ordinal));
    }
}
