// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// Fixed values of the internet mode: the configuration key of the allowed host names and its shipped local value (the internet
/// mode replaces it by the host of the public origin), how many proxies are trusted in a row, the HSTS lifetime, and the smallest
/// accepted prefix of the trusted proxy network per address family (a Docker network is a /16 or narrower).
/// </summary>
public static class DeploymentDefaults
{
    public const string AllowedHostsKey = "AllowedHosts";
    public const string LocalAllowedHosts = "localhost;127.0.0.1";
    public const char AllowedHostsSeparator = ';';
    public const int ForwardLimit = 1;
    public const int HstsMaxAgeDays = 365;
    public const int MinTrustedProxyPrefixLengthIPv4 = 16;
    public const int MinTrustedProxyPrefixLengthIPv6 = 64;
}
