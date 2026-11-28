// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// The endpoint rule for a provider the owner adds, stricter than <see cref="LlmProviderEndpointRule"/>: an absolute https URL, or an
/// absolute http URL to this machine (localhost, 127.0.0.1, ::1), without user info, query or fragment (a query would be dropped when
/// "models" is resolved against the URL, and it may carry a key). Surrounding spaces are trimmed and a trailing slash is added, so a
/// relative path such as "models" resolves below the endpoint; the result must fit the column.
/// </summary>
internal static class NewProviderBaseUrlRule
{
    private const char PathSeparator = '/';
    private const char QueryStart = '?';
    private const char FragmentStart = '#';

    /// <param name="baseUrl">The endpoint as sent</param>
    /// <returns>The normalised endpoint, or null when it is refused</returns>
    internal static string? Normalize(string? baseUrl)
    {
        var trimmed = baseUrl?.Trim();
        if (string.IsNullOrEmpty(trimmed)
            || !Uri.TryCreate(trimmed, UriKind.Absolute, out var uri)
            || !string.IsNullOrEmpty(uri.UserInfo)
            || !string.IsNullOrEmpty(uri.Query)
            || !string.IsNullOrEmpty(uri.Fragment)
            || trimmed.Contains(FragmentStart)
            || trimmed.Contains(QueryStart))
        {
            return null;
        }

        var allowedScheme = uri.Scheme == Uri.UriSchemeHttps
            || (uri.Scheme == Uri.UriSchemeHttp && LlmProviderEndpointRule.IsThisMachine(uri.DnsSafeHost));
        if (!allowedScheme)
        {
            return null;
        }

        var normalized = uri.AbsoluteUri.EndsWith(PathSeparator) ? uri.AbsoluteUri : uri.AbsoluteUri + PathSeparator;
        return normalized.Length <= FieldLimits.UrlLength ? normalized : null;
    }
}
