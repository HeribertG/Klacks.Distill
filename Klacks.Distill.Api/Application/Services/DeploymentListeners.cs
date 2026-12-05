// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using Klacks.Distill.Api.Application.Constants;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Where the API listens, as the configuration names it: the binding URLs (<c>urls</c>, also from <c>ASPNETCORE_URLS</c> and
/// <c>--urls</c>), the port settings (<c>http_ports</c>, <c>https_ports</c>, which listen on every interface) and the URLs of the
/// Kestrel endpoints (<c>Kestrel:Endpoints:*:Url</c>).
/// </summary>
/// <param name="Urls">The binding URLs separated by semicolons; null when none is configured</param>
/// <param name="HttpPorts">The configured <c>http_ports</c></param>
/// <param name="HttpsPorts">The configured <c>https_ports</c></param>
/// <param name="KestrelEndpointUrls">The URLs of the configured Kestrel endpoints</param>
public sealed record DeploymentListeners(string? Urls, string? HttpPorts, string? HttpsPorts, IReadOnlyList<string> KestrelEndpointUrls)
{
    private const string LocalhostName = "localhost";

    public static DeploymentListeners Unknown { get; } = new(null, null, null, []);

    /// <summary>
    /// True only when at least one binding URL is configured, every binding URL and every Kestrel endpoint names this computer
    /// (<c>localhost</c>, <c>127.0.0.1</c>, <c>[::1]</c>) and no port setting is set; anything unset or unreadable is false.
    /// </summary>
    public bool IsLoopbackOnly
    {
        get
        {
            var urls = Split(Urls);
            return urls.Count > 0
                && string.IsNullOrWhiteSpace(HttpPorts)
                && string.IsNullOrWhiteSpace(HttpsPorts)
                && urls.All(IsLoopbackUrl)
                && KestrelEndpointUrls.All(IsLoopbackUrl);
        }
    }

    /// <summary>True when the URL is absolute and its host is this computer.</summary>
    /// <param name="url">A binding URL</param>
    public static bool IsLoopbackUrl(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return false;
        }

        return string.Equals(uri.Host, LocalhostName, StringComparison.OrdinalIgnoreCase)
            || (IPAddress.TryParse(uri.Host, out var address) && IPAddress.IsLoopback(address));
    }

    internal static IReadOnlyList<string> Split(string? value) =>
        (value ?? string.Empty).Split(DeploymentDefaults.ListSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
