// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// The rule for the public origin of the internet mode: an absolute https address with a DNS host name (passkeys
/// cannot be bound to an IP address) of at least two labels (never
/// <c>localhost</c>, a name below <c>.localhost</c> or a single-label name) and nothing else (no user info, no
/// path other than "/", no query, no fragment). The normalised form is scheme, host and, when it is not 443, the port, in lower case,
/// as a browser writes it in the <c>Origin</c> header.
/// </summary>
public static class PublicOriginRule
{
    private const string RootPath = "/";
    private const char HostLabelSeparator = '.';
    private const string LocalhostSuffix = ".localhost";

    /// <param name="candidate">The configured value</param>
    public static string? Normalize(string? candidate)
    {
        var uri = Parse(candidate);
        return uri is null ? null : uri.GetLeftPart(UriPartial.Authority).ToLowerInvariant();
    }

    /// <summary>The host of a valid public origin, in lower case; null when the origin is invalid.</summary>
    /// <param name="candidate">The configured value</param>
    public static string? HostOf(string? candidate) => Parse(candidate)?.IdnHost.ToLowerInvariant();

    private static bool IsPublicName(string host) =>
        host.Contains(HostLabelSeparator)
        && !host.StartsWith(HostLabelSeparator)
        && !host.EndsWith(HostLabelSeparator)
        && !host.EndsWith(LocalhostSuffix, StringComparison.OrdinalIgnoreCase);

    private static Uri? Parse(string? candidate)
    {
        if (string.IsNullOrWhiteSpace(candidate) || !Uri.TryCreate(candidate.Trim(), UriKind.Absolute, out var uri))
        {
            return null;
        }

        var valid = uri.Scheme == Uri.UriSchemeHttps
            && uri.HostNameType == UriHostNameType.Dns
            && IsPublicName(uri.IdnHost)
            && uri.UserInfo.Length == 0
            && uri.AbsolutePath == RootPath
            && uri.Query.Length == 0
            && uri.Fragment.Length == 0;
        return valid ? uri : null;
    }
}
