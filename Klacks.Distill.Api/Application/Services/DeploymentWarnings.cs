// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Options;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// The warnings the start writes to the log; they never stop the start. In the internet mode: it is not ready to be open to the public
/// before the passkeys (L6) and the gate L7 (the password way with the authenticator code can be locked from outside, and there is no
/// passkey yet to sign in past such a lock; the recovery codes are the only way past it). In the local mode: an
/// <c>AllowedHosts</c> with <c>*</c>, or a binding that is not only this computer (a URL with another host, a wildcard host, or the
/// port settings, which listen on every interface), makes the local API reachable from elsewhere.
/// </summary>
public static class DeploymentWarnings
{
    public const string InternetModeNotPublicWarning =
        "Distill runs in the internet mode, which is not ready to be open to the public before the passkeys (L6) and the gate L7: anybody can lock the way in with password and authenticator code, and until passkeys exist only the recovery codes lead past such a lock. Let the reverse proxy through only the owner's address until then.";
    public const string AllowedHostsWildcardWarning =
        "AllowedHosts contains '*': the local API answers any host name, which opens it to DNS rebinding. Use localhost;127.0.0.1.";
    public const string NonLoopbackBindingWarning =
        "Distill listens on an address other than this computer (Urls, ASPNETCORE_URLS or the port settings); the local mode is meant for 127.0.0.1 only.";

    private const string LocalhostName = "localhost";

    /// <param name="options">The section <c>Distill:Deployment</c></param>
    /// <param name="allowedHosts">The configured <c>AllowedHosts</c></param>
    /// <param name="urls">The configured binding URLs (<c>urls</c>), separated by semicolons</param>
    /// <param name="httpPorts">The configured <c>http_ports</c></param>
    /// <param name="httpsPorts">The configured <c>https_ports</c></param>
    public static IReadOnlyList<string> Find(
        DeploymentOptions options, string? allowedHosts, string? urls, string? httpPorts, string? httpsPorts)
    {
        if (options.IsInternet)
        {
            return [InternetModeNotPublicWarning];
        }

        var warnings = new List<string>();
        if (Split(allowedHosts).Any(host => host.Contains(DeploymentDefaults.AnyHost, StringComparison.Ordinal)))
        {
            warnings.Add(AllowedHostsWildcardWarning);
        }

        if (!string.IsNullOrWhiteSpace(httpPorts) || !string.IsNullOrWhiteSpace(httpsPorts) || Split(urls).Any(url => !IsLoopbackUrl(url)))
        {
            warnings.Add(NonLoopbackBindingWarning);
        }

        return warnings;
    }

    private static IEnumerable<string> Split(string? value) =>
        (value ?? string.Empty).Split(DeploymentDefaults.ListSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static bool IsLoopbackUrl(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return false;
        }

        return string.Equals(uri.Host, LocalhostName, StringComparison.OrdinalIgnoreCase)
            || (IPAddress.TryParse(uri.Host, out var address) && IPAddress.IsLoopback(address));
    }
}
