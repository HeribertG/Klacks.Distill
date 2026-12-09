// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// Fixed values of the internet mode: the configuration key of the allowed host names and its shipped local value (the internet
/// mode replaces it by the host of the public origin), the host name <c>localhost</c> (the local mode forwards it to its listening
/// address), how many proxies are trusted in a row, the HSTS lifetime, and the smallest
/// accepted prefix of the trusted proxy network per address family (a Docker network is a /16 or narrower), the private ranges a proxy network must lie in (RFC 1918
/// and the IPv6 unique local range), the configuration keys the startup warnings read, how a unix domain socket
/// listener is written (<c>http://unix:/path</c>, the form Kestrel reads) and the file mode its socket gets (0660: the service user and
/// its group, the primary group of the service, which the reverse proxy alone shares).
/// </summary>
public static class DeploymentDefaults
{
    public const string AllowedHostsKey = "AllowedHosts";
    public const string LocalhostName = "localhost";
    public const string LocalAllowedHosts = LocalhostName + ";127.0.0.1";
    public const int ForwardLimit = 1;
    public const int HstsMaxAgeDays = 365;
    public const int MinTrustedProxyPrefixLengthIPv4 = 16;
    public const int MinTrustedProxyPrefixLengthIPv6 = 64;
    public const string UrlsKey = "urls";
    public const string HttpPortsKey = "http_ports";
    public const string HttpsPortsKey = "https_ports";
    public const string KestrelEndpointsKey = "Kestrel:Endpoints";
    public const string KestrelEndpointUrlKey = "Url";
    public const char ListSeparator = ';';
    public const string AnyHost = "*";
    public const string WarningsCategory = "Klacks.Distill.Api.Deployment";
    public const string SchemeDelimiter = "://";
    public const string UnixSocketHostPrefix = "unix:/";
    public const char UnixSocketPathEnd = ':';
    public const UnixFileMode UnixSocketFileMode =
        UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.GroupWrite;
    public const string LoopbackProxyNetworkIPv4 = "127.0.0.1/32";
    public const string LoopbackProxyNetworkIPv6 = "::1/128";
    public static readonly string[] PrivateNetworks = ["10.0.0.0/8", "172.16.0.0/12", "192.168.0.0/16", "fc00::/7"];
}
