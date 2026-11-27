// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// Accepts a Slack workspace base URL only as <c>https://&lt;label&gt;.slack.com/</c> or, for an Enterprise Grid organisation,
/// <c>https://&lt;label&gt;.enterprise.slack.com/</c>: https, no user info, no port, no path beyond "/", no query, no fragment, a
/// lower-case DNS label. Anything else gives null, so an open link is never built on a foreign or unsafe host.
/// </summary>
public static partial class SlackWorkspaceUrlRule
{
    private const string Root = "/";

    public static string? Normalize(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)
            || url.Length > FieldLimits.UrlLength
            || !Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps
            || uri.UserInfo.Length > 0
            || !uri.IsDefaultPort
            || uri.AbsolutePath != Root
            || uri.Query.Length > 0
            || uri.Fragment.Length > 0)
        {
            return null;
        }

        var host = uri.IdnHost.ToLowerInvariant();
        return WorkspaceHost().IsMatch(host) ? $"{Uri.UriSchemeHttps}{Uri.SchemeDelimiter}{host}{Root}" : null;
    }

    [GeneratedRegex(@"\A[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?(?:\.enterprise)?\.slack\.com\z", RegexOptions.CultureInvariant)]
    private static partial Regex WorkspaceHost();
}
