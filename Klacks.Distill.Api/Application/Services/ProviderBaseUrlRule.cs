// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// The one rule for an endpoint the owner sends, on create and on change: <see cref="LlmProviderEndpointRule"/> (https; http to this
/// machine; http to another machine only while the provider needs no key and holds none, so a key never travels over plain http to
/// another host), and in addition no query and no fragment (a query would be dropped when "models" is resolved against the URL, and it
/// may carry a key). Surrounding spaces are trimmed and a trailing slash is added, so a relative path such as "models" resolves below
/// the endpoint; the result must fit the column.
/// </summary>
internal static class ProviderBaseUrlRule
{
    private const char PathSeparator = '/';
    private const char QueryStart = '?';
    private const char FragmentStart = '#';

    /// <param name="baseUrl">The endpoint as sent</param>
    /// <param name="requiresApiKey">Whether the provider will need a key</param>
    /// <param name="hasApiKey">Whether the provider will hold a key after the change</param>
    /// <returns>The normalised endpoint, or null when it is refused</returns>
    internal static string? Normalize(string? baseUrl, bool requiresApiKey, bool hasApiKey)
    {
        var trimmed = baseUrl?.Trim();
        if (string.IsNullOrEmpty(trimmed)
            || trimmed.Contains(QueryStart)
            || trimmed.Contains(FragmentStart)
            || !LlmProviderEndpointRule.IsAllowed(trimmed, requiresApiKey, hasApiKey)
            || !Uri.TryCreate(trimmed, UriKind.Absolute, out var uri))
        {
            return null;
        }

        return WithTrailingSlash(uri);
    }

    /// <summary>
    /// The rule for the one host of a container network that may be reached over plain http (the speech service of a company server):
    /// plain http only, no user info, no query, no fragment, and the host must be the internal host; the result must fit the column.
    /// </summary>
    /// <param name="url">The address as configured</param>
    /// <param name="isInternalHost">Tells whether a host is the configured internal host</param>
    /// <returns>The normalised address, or null when it is refused</returns>
    internal static string? NormalizeInternalHttp(string? url, Func<string, bool> isInternalHost)
    {
        var trimmed = url?.Trim();
        if (string.IsNullOrEmpty(trimmed)
            || trimmed.Contains(QueryStart)
            || trimmed.Contains(FragmentStart)
            || !Uri.TryCreate(trimmed, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttp
            || !string.IsNullOrEmpty(uri.UserInfo)
            || !isInternalHost(uri.DnsSafeHost))
        {
            return null;
        }

        return WithTrailingSlash(uri);
    }

    private static string? WithTrailingSlash(Uri uri)
    {
        var normalized = uri.AbsoluteUri.EndsWith(PathSeparator) ? uri.AbsoluteUri : uri.AbsoluteUri + PathSeparator;
        return normalized.Length <= FieldLimits.UrlLength ? normalized : null;
    }
}
