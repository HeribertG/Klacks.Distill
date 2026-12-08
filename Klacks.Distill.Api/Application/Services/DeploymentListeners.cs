// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.OwnerNotifications;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Where the API listens, as the configuration names it: the binding URLs (<c>urls</c>, also from <c>ASPNETCORE_URLS</c> and
/// <c>--urls</c>), the port settings (<c>http_ports</c>, <c>https_ports</c>, which listen on every interface) and the URLs of the
/// Kestrel endpoints (<c>Kestrel:Endpoints:*:Url</c>). A binding URL is either TCP (an address and a port) or a unix domain socket
/// (<c>http://unix:/run/distill/api.sock</c>).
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
    /// True only when at least one binding URL is configured, every binding URL and every Kestrel endpoint is a unix domain socket
    /// (<c>http://unix:/path</c>) and no port setting is set; anything unset or unreadable is false. Such an API has no TCP port at all:
    /// only a process that may open the socket file can reach it.
    /// </summary>
    public bool IsUnixSocketOnly
    {
        get
        {
            var urls = Split(Urls);
            return urls.Count > 0
                && string.IsNullOrWhiteSpace(HttpPorts)
                && string.IsNullOrWhiteSpace(HttpsPorts)
                && urls.All(IsUnixSocketUrl)
                && KestrelEndpointUrls.All(IsUnixSocketUrl);
        }
    }

    /// <summary>True when at least one binding URL or Kestrel endpoint is a unix domain socket.</summary>
    public bool HasUnixSocket => Split(Urls).Any(IsUnixSocketUrl) || KestrelEndpointUrls.Any(IsUnixSocketUrl);

    /// <summary>The socket files of the unix domain socket listeners, in the order configured.</summary>
    public IReadOnlyList<string> UnixSocketPaths =>
        Split(Urls).Concat(KestrelEndpointUrls).Select(UnixSocketPathOf).OfType<string>().ToList();

    /// <summary>True when the URL names a unix domain socket the way Kestrel reads it (<c>http://unix:/path</c>).</summary>
    /// <param name="url">A binding URL</param>
    public static bool IsUnixSocketUrl(string url) => UnixSocketPathOf(url) is not null;

    /// <summary>The socket file of a unix domain socket URL (Kestrel ends the path at the next colon, a path base follows it); null otherwise.</summary>
    /// <param name="url">A binding URL</param>
    public static string? UnixSocketPathOf(string url)
    {
        var schemeEnd = url.IndexOf(DeploymentDefaults.SchemeDelimiter, StringComparison.Ordinal);
        if (schemeEnd <= 0)
        {
            return null;
        }

        var rest = url[(schemeEnd + DeploymentDefaults.SchemeDelimiter.Length)..];
        if (!rest.StartsWith(DeploymentDefaults.UnixSocketHostPrefix, StringComparison.Ordinal))
        {
            return null;
        }

        var path = rest[(DeploymentDefaults.UnixSocketHostPrefix.Length - 1)..];
        var pathEnd = path.IndexOf(DeploymentDefaults.UnixSocketPathEnd);
        var socketPath = pathEnd < 0 ? path : path[..pathEnd];
        return socketPath.Length > 1 ? socketPath : null;
    }

    /// <summary>The first binding URL that is a plain address (<see cref="LinkBaseUrlRule"/>) on this computer, null when there is none.</summary>
    /// <param name="urls">The binding URLs separated by semicolons</param>
    public static string? FirstLoopbackAddress(string? urls)
    {
        foreach (var url in Split(urls))
        {
            if (IsLoopbackUrl(url) && !IsUnixSocketUrl(url) && LinkBaseUrlRule.TryNormalize(url, out var address) && address is not null)
            {
                return address;
            }
        }

        return null;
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
