// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Sockets;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// The configuration part of the start check of the internet mode (fail closed): it names every setting that is missing or wrong, and
/// the start stops when it names one. The local mode is never checked. Conditions that need the database run after the migration
/// (<c>InternetModeOwnerStartup</c>); later deliveries add theirs there (an authenticator or a passkey for an existing owner) and here (the key ring
/// protected by a certificate, checked where the key ring is registered).
/// The reverse proxy is trusted in exactly one of two ways. A proxy on the same server reaches the API over a unix domain socket: every
/// listener is such a socket (<see cref="DeploymentListeners.IsUnixSocketOnly"/>) and <c>TrustedProxyNetwork</c> is empty; only a
/// process that may open the socket file (the proxy) can send forwarded headers. A proxy elsewhere (a Docker network) connects over TCP
/// from a private network of its own (RFC 1918 or IPv6 unique local, not wider than a /16 or a /64), and no listener is a socket.
/// Loopback (<c>127.0.0.1/32</c>, <c>::1/128</c>) is never trusted: every process of the server can open a loopback port and would set the
/// client address the sign-in brake counts (refused since the unix socket replaced it before gate L7).
/// </summary>
public static class InternetModeStartupCheck
{
    public const string UnknownModeProblem = "Distill:Deployment:Mode must be Local or Internet.";
    public const string PublicOriginProblem =
        "Distill:Deployment:PublicOrigin must be an https address with a host name and nothing else (no path, query, fragment or user info).";
    public const string TrustedProxyNetworkMissingProblem =
        "Distill:Deployment:TrustedProxyNetwork must name the network of the reverse proxy in CIDR form (for example 172.30.0.0/24), unless the API listens on unix domain sockets alone (Urls=http://unix:/run/distill/api.sock).";
    public const string TrustedProxyNetworkTooWideProblem =
        "Distill:Deployment:TrustedProxyNetwork is too wide; it must be the reverse proxy's own network, never a whole address range.";
    public const string TrustedProxyNetworkNotPrivateProblem =
        "Distill:Deployment:TrustedProxyNetwork must lie in a private range (10.0.0.0/8, 172.16.0.0/12, 192.168.0.0/16 or fc00::/7).";
    public const string LoopbackProxyProblem =
        "Distill:Deployment:TrustedProxyNetwork must not be loopback (127.0.0.1/32 or ::1/128): every process of the server can open a loopback port. A proxy on the same server connects over a unix domain socket (Urls=http://unix:/run/distill/api.sock, TrustedProxyNetwork empty).";
    public const string UnixSocketWithProxyNetworkProblem =
        "Distill:Deployment:TrustedProxyNetwork must be empty when the API listens on unix domain sockets alone; the socket is the trusted proxy.";
    public const string MixedListenersProblem =
        "The API must listen either on unix domain sockets alone or on TCP alone in the internet mode, never on both.";
    public const string AllowedHostsProblem =
        "AllowedHosts must not be set to anything but the host of Distill:Deployment:PublicOrigin in the internet mode; it is derived from it.";

    /// <summary>The problems of the configuration; empty when the installation may start.</summary>
    /// <param name="options">The section <c>Distill:Deployment</c></param>
    /// <param name="configuredAllowedHosts">The configured value of <c>AllowedHosts</c>; the shipped local value is replaced, not refused</param>
    /// <param name="listeners">Where the API listens; without it only a private proxy network over TCP can be accepted</param>
    public static IReadOnlyList<string> FindProblems(
        DeploymentOptions options, string? configuredAllowedHosts, DeploymentListeners? listeners = null)
    {
        if (!Enum.IsDefined(options.Mode))
        {
            return [UnknownModeProblem];
        }

        if (options.Mode == DeploymentMode.Local)
        {
            return [];
        }

        var problems = new List<string>();
        var host = PublicOriginRule.HostOf(options.PublicOrigin);
        if (host is null)
        {
            problems.Add(PublicOriginProblem);
        }

        problems.AddRange(FindProxyProblems(options.TrustedProxyNetwork, listeners ?? DeploymentListeners.Unknown));

        if (!AllowedHostsFit(configuredAllowedHosts, host))
        {
            problems.Add(AllowedHostsProblem);
        }

        return problems;
    }

    /// <summary>True when the proxy is trusted by its unix domain socket: every listener is a socket and no proxy network is set.</summary>
    /// <param name="trustedProxyNetwork">The configured <c>TrustedProxyNetwork</c></param>
    /// <param name="listeners">Where the API listens</param>
    public static bool TrustsUnixSocketProxy(string? trustedProxyNetwork, DeploymentListeners listeners) =>
        listeners.IsUnixSocketOnly && string.IsNullOrWhiteSpace(trustedProxyNetwork);

    private static IEnumerable<string> FindProxyProblems(string? trustedProxyNetwork, DeploymentListeners listeners)
    {
        if (listeners.IsUnixSocketOnly)
        {
            return string.IsNullOrWhiteSpace(trustedProxyNetwork) ? [] : [UnixSocketWithProxyNetworkProblem];
        }

        if (listeners.HasUnixSocket)
        {
            return [MixedListenersProblem];
        }

        if (!TryParseNetwork(trustedProxyNetwork, out var network))
        {
            return [TrustedProxyNetworkMissingProblem];
        }

        if (IsLoopbackProxy(network))
        {
            return [LoopbackProxyProblem];
        }

        if (network.PrefixLength < MinPrefixLength(network))
        {
            return [TrustedProxyNetworkTooWideProblem];
        }

        return IsPrivate(network) ? [] : [TrustedProxyNetworkNotPrivateProblem];
    }

    /// <summary>Parses the trusted proxy network; a bare address without a prefix length is not a network.</summary>
    /// <param name="value">The configured CIDR</param>
    /// <param name="network">The parsed network</param>
    public static bool TryParseNetwork(string? value, out IPNetwork network)
    {
        network = default;
        return !string.IsNullOrWhiteSpace(value) && value.Contains('/') && IPNetwork.TryParse(value.Trim(), out network);
    }

    /// <summary>True for exactly <c>127.0.0.1/32</c> or <c>::1/128</c>, the loopback forms that are refused as a proxy network.</summary>
    /// <param name="network">The parsed trusted proxy network</param>
    public static bool IsLoopbackProxy(IPNetwork network) =>
        network.Equals(IPNetwork.Parse(DeploymentDefaults.LoopbackProxyNetworkIPv4))
        || network.Equals(IPNetwork.Parse(DeploymentDefaults.LoopbackProxyNetworkIPv6));

    private static bool IsPrivate(IPNetwork network) =>
        DeploymentDefaults.PrivateNetworks
            .Select(IPNetwork.Parse)
            .Any(range => range.BaseAddress.AddressFamily == network.BaseAddress.AddressFamily
                && range.PrefixLength <= network.PrefixLength
                && range.Contains(network.BaseAddress));

    private static int MinPrefixLength(IPNetwork network) =>
        network.BaseAddress.AddressFamily == AddressFamily.InterNetworkV6
            ? DeploymentDefaults.MinTrustedProxyPrefixLengthIPv6
            : DeploymentDefaults.MinTrustedProxyPrefixLengthIPv4;

    private static bool AllowedHostsFit(string? configured, string? host)
    {
        if (string.IsNullOrWhiteSpace(configured) || string.Equals(configured.Trim(), DeploymentDefaults.LocalAllowedHosts, StringComparison.Ordinal))
        {
            return true;
        }

        return host is not null && string.Equals(configured.Trim(), host, StringComparison.OrdinalIgnoreCase);
    }
}
