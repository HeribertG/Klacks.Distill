// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// The stricter rule for an address a web search proposed (untrusted text). An endpoint must pass <see cref="ProviderBaseUrlRule"/>
/// and, in addition: https only, the default port, a DNS host name written in ASCII (no IP literal, no internationalised name, no label
/// that starts with "xn--": its punycode form looks like another name), at least one dot, a last label with a letter, not this machine and not below ".localhost"; no control, format or white-space
/// character anywhere; at most <see cref="WebSearchLimits.UrlMaxLength"/> characters after normalising. A docs page follows the same
/// rules without the trailing slash and must lie on the registrable domain of the endpoint (the last two host labels, three under
/// a two-letter country domain with a second level such as co, com, org, net, gov, edu or ac; there is no public suffix list, so a
/// shared host such as github.io counts as one domain); otherwise it is dropped, never fetched. The provider id is "web-" and the
/// host with every character other than a-z and 0-9 as a hyphen; none when it would not fit the id column.
/// </summary>
internal static class WebProviderUrlRule
{
    private const string IdPrefix = "web-";
    private const char IdSeparator = '-';
    private const char LabelSeparator = '.';
    private const string LocalhostSuffix = ".localhost";
    private const string PunycodePrefix = "xn--";
    private const int CountryCodeLength = 2;
    private const int PlainDomainLabels = 2;
    private const int SecondLevelDomainLabels = 3;
    private static readonly HashSet<string> SecondLevelLabels = new(StringComparer.Ordinal) { "co", "com", "org", "net", "gov", "edu", "ac" };

    /// <param name="raw">The endpoint as the model wrote it</param>
    /// <returns>The normalised endpoint with a trailing slash, or null when it is refused</returns>
    internal static string? NormalizeBaseUrl(string? raw)
    {
        var trimmed = raw?.Trim();
        if (string.IsNullOrEmpty(trimmed) || trimmed.Length > WebSearchLimits.UrlMaxLength || HasUnsafeCharacter(trimmed))
        {
            return null;
        }

        var normalized = ProviderBaseUrlRule.Normalize(trimmed, true, true);
        return normalized is not null
            && normalized.Length <= WebSearchLimits.UrlMaxLength
            && Uri.TryCreate(normalized, UriKind.Absolute, out var uri)
            && IsPublicHttpsHost(uri)
                ? normalized
                : null;
    }

    /// <param name="raw">The docs page as the model wrote it</param>
    /// <param name="normalizedBaseUrl">The endpoint, already normalised by <see cref="NormalizeBaseUrl"/></param>
    /// <returns>The docs page, or null when it breaks the rule or lies on another registrable domain</returns>
    internal static string? NormalizeDocsUrl(string? raw, string normalizedBaseUrl)
    {
        var trimmed = raw?.Trim();
        if (string.IsNullOrEmpty(trimmed)
            || trimmed.Length > WebSearchLimits.UrlMaxLength
            || HasUnsafeCharacter(trimmed)
            || !Uri.TryCreate(trimmed, UriKind.Absolute, out var docs)
            || !Uri.TryCreate(normalizedBaseUrl, UriKind.Absolute, out var endpoint)
            || !IsPublicHttpsHost(docs)
            || !string.IsNullOrEmpty(docs.UserInfo)
            || !string.IsNullOrEmpty(docs.Query)
            || !string.IsNullOrEmpty(docs.Fragment)
            || docs.AbsoluteUri.Length > WebSearchLimits.UrlMaxLength)
        {
            return null;
        }

        return string.Equals(RegistrableDomainOf(docs.Host), RegistrableDomainOf(endpoint.Host), StringComparison.OrdinalIgnoreCase)
            ? docs.AbsoluteUri
            : null;
    }

    /// <param name="normalizedBaseUrl">An endpoint that passed <see cref="NormalizeBaseUrl"/></param>
    /// <returns>The provider id, or null when the host is too long for the id column</returns>
    internal static string? ProviderIdOf(string normalizedBaseUrl)
    {
        if (!Uri.TryCreate(normalizedBaseUrl, UriKind.Absolute, out var uri))
        {
            return null;
        }

        var slug = new StringBuilder(IdPrefix.Length + uri.Host.Length).Append(IdPrefix);
        foreach (var character in uri.Host.ToLowerInvariant())
        {
            slug.Append(char.IsAsciiLetterLower(character) || char.IsAsciiDigit(character) ? character : IdSeparator);
        }

        return slug.Length <= FieldLimits.ProviderIdLength ? slug.ToString() : null;
    }

    private static bool IsPublicHttpsHost(Uri uri)
    {
        var host = uri.Host;
        return uri.Scheme == Uri.UriSchemeHttps
            && uri.IsDefaultPort
            && uri.HostNameType == UriHostNameType.Dns
            && string.Equals(host, uri.IdnHost, StringComparison.Ordinal)
            && host.Contains(LabelSeparator)
            && !host.EndsWith(LabelSeparator)
            && host[(host.LastIndexOf(LabelSeparator) + 1)..].Any(char.IsAsciiLetter)
            && !host.Split(LabelSeparator).Any(label => label.StartsWith(PunycodePrefix, StringComparison.OrdinalIgnoreCase))
            && !LlmProviderEndpointRule.IsThisMachine(host)
            && !host.EndsWith(LocalhostSuffix, StringComparison.OrdinalIgnoreCase);
    }

    private static string RegistrableDomainOf(string host)
    {
        var labels = host.Split(LabelSeparator);
        if (labels.Length <= PlainDomainLabels)
        {
            return host;
        }

        var keep = labels[^1].Length == CountryCodeLength && SecondLevelLabels.Contains(labels[^2]) ? SecondLevelDomainLabels : PlainDomainLabels;
        return string.Join(LabelSeparator, labels[^keep..]);
    }

    private static bool HasUnsafeCharacter(string text) =>
        text.Any(character => char.IsControl(character)
            || char.IsWhiteSpace(character)
            || CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.Format);
}
