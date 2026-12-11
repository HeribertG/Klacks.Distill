// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Application.OwnerNotifications;

/// <summary>
/// The one rule for the address a message links into Distill with (the address Distill listens on): an absolute http or https address with a
/// host and an optional port and nothing else (no user information, no query, no fragment, no path, no backslash, no <c>@</c>, no
/// character outside printable ASCII, which also refuses white space, control, zero-width and full-width characters), at most
/// <see cref="FieldLimits.LinkBaseUrlLength"/> characters. Blank means "no link". The address is never taken from a request, only
/// from the listening addresses of the configuration.
/// </summary>
public static class LinkBaseUrlRule
{
    private const string ForbiddenCharacters = "\\?#@";
    private const char FirstPrintableAscii = '!';
    private const char LastPrintableAscii = '~';

    /// <param name="raw">A listening address; null or blank means no link</param>
    /// <param name="normalized">The address in canonical form without a trailing slash, null for "no link" and when refused</param>
    /// <returns>True when the value is blank or a plain address, false when it is refused</returns>
    public static bool TryNormalize(string? raw, out string? normalized)
    {
        normalized = null;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return true;
        }

        var trimmed = raw.Trim();
        if (trimmed.Length > FieldLimits.LinkBaseUrlLength
            || trimmed.Any(character => character is < FirstPrintableAscii or > LastPrintableAscii || ForbiddenCharacters.Contains(character)))
        {
            return false;
        }

        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            || string.IsNullOrEmpty(uri.Host)
            || !string.IsNullOrEmpty(uri.UserInfo)
            || !string.IsNullOrEmpty(uri.Query)
            || !string.IsNullOrEmpty(uri.Fragment)
            || uri.AbsolutePath.TrimEnd(OwnerNotificationRules.UrlPathSeparator).Length > 0)
        {
            return false;
        }

        var canonical = uri.GetLeftPart(UriPartial.Authority);
        if (canonical.Length > FieldLimits.LinkBaseUrlLength)
        {
            return false;
        }

        normalized = canonical;
        return true;
    }

    /// <param name="baseUrl">An address that <see cref="TryNormalize"/> accepted</param>
    public static string DashboardUrl(string baseUrl) =>
        baseUrl.TrimEnd(OwnerNotificationRules.UrlPathSeparator) + OwnerNotificationRules.DashboardPath;

    /// <param name="baseUrl">An address that <see cref="TryNormalize"/> accepted</param>
    /// <returns>The page that cancels the announced changes with a code of the authenticator app, without a sign-in</returns>
    public static string CancelChangesUrl(string baseUrl) =>
        baseUrl.TrimEnd(OwnerNotificationRules.UrlPathSeparator) + OwnerNotificationRules.CancelChangesPath;
}
