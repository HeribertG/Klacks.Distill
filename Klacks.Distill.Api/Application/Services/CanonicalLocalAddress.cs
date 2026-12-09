// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Options;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// The one address Distill on this computer is opened under, so the browser keeps a single origin (its storage, such as the theme and
/// the language, and the session cookie belong to one origin). In the local mode it is <see cref="DeploymentOptions.ListeningAddress"/>
/// (the first loopback address of <c>urls</c>, <c>http://127.0.0.1:5080</c> by default) when that address has a fixed port, is not the
/// name <c>localhost</c> itself and its host is accepted by the host filtering; otherwise there is none and nothing is forwarded. The
/// internet mode has none (the public origin rules there). Only the host name <c>localhost</c> is forwarded to it. The address comes
/// from the configuration alone, never from a request.
/// </summary>
public static class CanonicalLocalAddress
{
    private const int DynamicPort = 0;

    /// <summary>The canonical address of this installation, or null when requests for <c>localhost</c> are not forwarded.</summary>
    /// <param name="options">The section <c>Distill:Deployment</c> with the listening URLs filled in</param>
    /// <param name="allowedHosts">The host names the host filtering accepts (<c>AllowedHosts</c>); <c>*</c> accepts every host</param>
    /// <returns>The canonical address without a trailing slash, or null when nothing is forwarded</returns>
    public static string? Of(DeploymentOptions options, IEnumerable<string> allowedHosts)
    {
        if (options.IsInternet || options.ListeningAddress is not { } address || !Uri.TryCreate(address, UriKind.Absolute, out var uri))
        {
            return null;
        }

        if (uri.Port == DynamicPort || IsForwardedHost(uri.Host))
        {
            return null;
        }

        var accepted = allowedHosts.Any(host =>
            string.Equals(host, DeploymentDefaults.AnyHost, StringComparison.Ordinal)
            || string.Equals(host, uri.Host, StringComparison.OrdinalIgnoreCase));
        return accepted ? address : null;
    }

    /// <summary>True for the host name <c>localhost</c> in any case, without a port; any other name is false.</summary>
    /// <param name="host">The host of a request, without its port</param>
    public static bool IsForwardedHost(string host) =>
        string.Equals(host, DeploymentDefaults.LocalhostName, StringComparison.OrdinalIgnoreCase);
}
