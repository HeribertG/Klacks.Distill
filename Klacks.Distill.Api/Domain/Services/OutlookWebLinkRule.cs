// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// Accepts a webLink from Microsoft Graph only as an https address on <c>outlook.live.com</c>, <c>outlook.office.com</c> or
/// <c>outlook.office365.com</c> (the hosts seen for personal and Microsoft 365 mailboxes), on the path <c>/owa/</c> with a non-empty
/// query, without user info, own port or fragment, and at most eight times <see cref="FieldLimits.UrlLength"/> characters (an item
/// id is long). Anything else gives null, so the browser is never sent to a host Distill did not name.
/// </summary>
public static class OutlookWebLinkRule
{
    private const string OwaPath = "/owa/";
    private const int MaxLengthFactor = 8;

    private static readonly string[] AllowedHosts = ["outlook.live.com", "outlook.office.com", "outlook.office365.com"];

    public static string? Normalize(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)
            || url.Length > FieldLimits.UrlLength * MaxLengthFactor
            || !Uri.TryCreate(url, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps
            || uri.UserInfo.Length > 0
            || !uri.IsDefaultPort
            || uri.Fragment.Length > 0
            || uri.Query.Length <= 1
            || !string.Equals(uri.AbsolutePath, OwaPath, StringComparison.Ordinal)
            || !AllowedHosts.Contains(uri.IdnHost.ToLowerInvariant(), StringComparer.Ordinal))
        {
            return null;
        }

        return uri.AbsoluteUri;
    }
}
