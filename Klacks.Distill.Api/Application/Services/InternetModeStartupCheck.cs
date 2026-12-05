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
/// (<c>InternetModeOwnerStartup</c>); later deliveries add theirs there (TOTP set up for an existing owner) and here (the key ring
/// protected by a certificate, checked where the key ring is registered).
/// The trusted proxy network is either a private network of the proxy (RFC 1918 or IPv6 unique local, not wider than a /16 or a /64), or
/// exactly this computer (<c>127.0.0.1/32</c> or <c>::1/128</c>) for a proxy on the same server. The loopback form is accepted only when
/// the API itself listens on this computer alone (<see cref="DeploymentListeners.IsLoopbackOnly"/>): then every connection that reaches it
/// comes from a process of this server, and the proxy is the only one meant to send forwarded headers.
/// </summary>
public static class InternetModeStartupCheck
{
    private const int IPv4HostPrefixLength = 32;
    private const int IPv6HostPrefixLength = 128;

    public const string UnknownModeProblem = "Distill:Deployment:Mode must be Local or Internet.";
    public const string PublicOriginProblem =
        "Distill:Deployment:PublicOrigin must be an https address with a host name and nothing else (no path, query, fragment or user info).";
    public const string TrustedProxyNetworkMissingProblem =
        "Distill:Deployment:TrustedProxyNetwork must name the network of the reverse proxy in CIDR form (for example 172.30.0.0/24).";
    public const string TrustedProxyNetworkTooWideProblem =
        "Distill:Deployment:TrustedProxyNetwork is too wide; it must be the reverse proxy's own network, never a whole address range.";
    public const string TrustedProxyNetworkNotPrivateProblem =
        "Distill:Deployment:TrustedProxyNetwork must lie in a private range (10.0.0.0/8, 172.16.0.0/12, 192.168.0.0/16 or fc00::/7).";
    public const string LoopbackProxyNeedsLoopbackListenerProblem =
        "Distill:Deployment:TrustedProxyNetwork names this computer, which is accepted only when the API listens on this computer alone (Urls with 127.0.0.1, [::1] or localhost only, no port settings, no other Kestrel endpoint).";
    public const string AllowedHostsProblem =
        "AllowedHosts must not be set to anything but the host of Distill:Deployment:PublicOrigin in the internet mode; it is derived from it.";

    /// <summary>The problems of the configuration; empty when the installation may start.</summary>
    /// <param name="options">The section <c>Distill:Deployment</c></param>
    /// <param name="configuredAllowedHosts">The configured value of <c>AllowedHosts</c>; the shipped local value is replaced, not refused</param>
    /// <param name="listeners">Where the API listens; without it a loopback proxy is refused</param>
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

        if (!TryParseNetwork(options.TrustedProxyNetwork, out var network))
        {
            problems.Add(TrustedProxyNetworkMissingProblem);
        }
        else if (IsLoopbackProxy(network))
        {
            if (listeners?.IsLoopbackOnly != true)
            {
                problems.Add(LoopbackProxyNeedsLoopbackListenerProblem);
            }
        }
        else if (network.PrefixLength < MinPrefixLength(network))
        {
            problems.Add(TrustedProxyNetworkTooWideProblem);
        }
        else if (!IsPrivate(network))
        {
            problems.Add(TrustedProxyNetworkNotPrivateProblem);
        }

        if (!AllowedHostsFit(configuredAllowedHosts, host))
        {
            problems.Add(AllowedHostsProblem);
        }

        return problems;
    }

    /// <summary>Parses the trusted proxy network; a bare address without a prefix length is not a network.</summary>
    /// <param name="value">The configured CIDR</param>
    /// <param name="network">The parsed network</param>
    public static bool TryParseNetwork(string? value, out IPNetwork network)
    {
        network = default;
        return !string.IsNullOrWhiteSpace(value) && value.Contains('/') && IPNetwork.TryParse(value.Trim(), out network);
    }

    /// <summary>True for exactly <c>127.0.0.1/32</c> or <c>::1/128</c>, the address a proxy on the same server connects from.</summary>
    /// <param name="network">The parsed trusted proxy network</param>
    public static bool IsLoopbackProxy(IPNetwork network) =>
        (network.BaseAddress.Equals(IPAddress.Loopback) && network.PrefixLength == IPv4HostPrefixLength)
        || (network.BaseAddress.Equals(IPAddress.IPv6Loopback) && network.PrefixLength == IPv6HostPrefixLength);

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
