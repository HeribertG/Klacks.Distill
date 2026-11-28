// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// The one rule for where an LLM provider may be called, so a key is never sent over an unencrypted or odd connection.
/// Allowed: an absolute https URL; an absolute http URL to this machine (localhost, 127.0.0.1, ::1); an absolute http URL to
/// another host only when the provider needs no key and no key is stored or being stored. Never allowed: other schemes,
/// relative or empty URLs, and URLs with user info.
/// </summary>
internal static class LlmProviderEndpointRule
{
    private const string LocalHostName = "localhost";

    /// <param name="baseUrl">The endpoint the provider would be called at</param>
    /// <param name="requiresApiKey">Whether the provider needs a key to work</param>
    /// <param name="hasApiKey">Whether a key is stored, or is being stored in the same change</param>
    internal static bool IsAllowed(string? baseUrl, bool requiresApiKey, bool hasApiKey)
    {
        if (string.IsNullOrWhiteSpace(baseUrl)
            || !Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri)
            || !string.IsNullOrEmpty(uri.UserInfo))
        {
            return false;
        }

        if (uri.Scheme == Uri.UriSchemeHttps)
        {
            return true;
        }

        return uri.Scheme == Uri.UriSchemeHttp && (IsThisMachine(uri.DnsSafeHost) || (!requiresApiKey && !hasApiKey));
    }

    /// <summary>
    /// True when both URLs are absolute and name the same scheme, host and port (path and case do not matter).
    /// </summary>
    /// <param name="storedBaseUrl">The endpoint stored today; null or unparsable counts as different</param>
    /// <param name="newBaseUrl">The endpoint the change would store</param>
    internal static bool IsSameEndpoint(string? storedBaseUrl, string? newBaseUrl) =>
        Uri.TryCreate(storedBaseUrl, UriKind.Absolute, out var stored)
        && Uri.TryCreate(newBaseUrl, UriKind.Absolute, out var changed)
        && stored.Scheme == changed.Scheme
        && stored.Port == changed.Port
        && string.Equals(stored.DnsSafeHost, changed.DnsSafeHost, StringComparison.OrdinalIgnoreCase);

    internal static bool IsThisMachine(string host) =>
        string.Equals(host, LocalHostName, StringComparison.OrdinalIgnoreCase)
        || (IPAddress.TryParse(host, out var address) && IPAddress.IsLoopback(address));
}
