// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Net;
using System.Net.Sockets;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// Which brake counters an attempt counts on (login design §7.2), one list per way, always the whole-way counter first: the password
/// way (sign-in with the password, later with the authenticator code) counts on <c>pw:global</c> and the address counter
/// <c>pw:ip:&lt;prefix&gt;</c>; the recovery-code way (delivery L4) on <c>rc:global</c> and the same address counter, so flooding the
/// password way never locks the way back; the password change of a signed-in session on <c>pwchange:session:&lt;id&gt;</c> alone, so
/// a locked password way never keeps the owner from changing the password. Passkeys and external accounts cannot be guessed and count on
/// nothing. The address is the one the server knows (after the trusted proxy): IPv4 as it is, IPv6 cut to its /64 network (one
/// subscriber); an unknown or unreadable address counts in one shared bucket, never in none.
/// </summary>
public static class AuthThrottleCounters
{
    public const string PasswordPathKey = "pw:global";
    public const string RecoveryPathKey = "rc:global";
    public const string AddressKeyPrefix = "pw:ip:";
    public const string UnknownAddress = "unknown";
    public const string PasswordChangeKeyPrefix = "pwchange:session:";

    private const int BitsPerByte = 8;

    private static readonly string Ipv6PrefixSuffix = "/" + AuthThrottleDefaults.Ipv6PrefixBits.ToString(CultureInfo.InvariantCulture);

    public static AuthThrottlePolicy AddressPolicy { get; } = new(
        AuthThrottleDefaults.AddressMaxFailures,
        TimeSpan.FromMinutes(AuthThrottleDefaults.AddressWindowMinutes),
        TimeSpan.FromMinutes(AuthThrottleDefaults.AddressLockMinutes),
        TimeSpan.FromMinutes(AuthThrottleDefaults.AddressLockMinutes),
        false);

    public static AuthThrottlePolicy PasswordPathPolicy { get; } = new(
        AuthThrottleDefaults.PasswordPathMaxFailures,
        TimeSpan.FromHours(AuthThrottleDefaults.PasswordPathWindowHours),
        TimeSpan.FromMinutes(AuthThrottleDefaults.PasswordPathFirstLockMinutes),
        TimeSpan.FromHours(AuthThrottleDefaults.PasswordPathMaxLockHours),
        true);

    public static AuthThrottlePolicy RecoveryPathPolicy { get; } = new(
        AuthThrottleDefaults.RecoveryPathMaxFailures,
        TimeSpan.FromHours(AuthThrottleDefaults.RecoveryPathWindowHours),
        TimeSpan.FromMinutes(AuthThrottleDefaults.RecoveryPathLockMinutes),
        TimeSpan.FromMinutes(AuthThrottleDefaults.RecoveryPathLockMinutes),
        false);

    public static AuthThrottlePolicy PasswordChangePolicy { get; } = new(
        AuthThrottleDefaults.PasswordChangeMaxFailures,
        TimeSpan.FromMinutes(AuthThrottleDefaults.PasswordChangeWindowMinutes),
        TimeSpan.FromMinutes(AuthThrottleDefaults.PasswordChangeLockMinutes),
        TimeSpan.FromMinutes(AuthThrottleDefaults.PasswordChangeLockMinutes),
        false);

    /// <summary>The longest window of any counter: a row whose window began earlier and that holds no lock is stale.</summary>
    public static TimeSpan LongestWindow { get; } = new[]
    {
        AddressPolicy.Window, PasswordPathPolicy.Window, RecoveryPathPolicy.Window, PasswordChangePolicy.Window,
    }.Max();

    /// <param name="ip">The client address of the attempt, or null when the server does not know it</param>
    public static IReadOnlyList<AuthThrottleCounter> ForPassword(string? ip) =>
    [
        new(PasswordPathKey, PasswordPathPolicy, AuthThrottleScope.PasswordPath),
        new(AddressKey(ip), AddressPolicy, AuthThrottleScope.Address),
    ];

    /// <param name="ip">The client address of the attempt, or null when the server does not know it</param>
    public static IReadOnlyList<AuthThrottleCounter> ForRecoveryCode(string? ip) =>
    [
        new(RecoveryPathKey, RecoveryPathPolicy, AuthThrottleScope.RecoveryPath),
        new(AddressKey(ip), AddressPolicy, AuthThrottleScope.Address),
    ];

    /// <param name="sessionId">The session that asks for the change</param>
    public static IReadOnlyList<AuthThrottleCounter> ForPasswordChange(Guid sessionId) =>
    [
        new(PasswordChangeKeyPrefix + sessionId.ToString("N", CultureInfo.InvariantCulture), PasswordChangePolicy, AuthThrottleScope.PasswordChange),
    ];

    /// <param name="ip">The client address, or null when the server does not know it</param>
    public static string AddressKey(string? ip)
    {
        if (ip is null || !IPAddress.TryParse(ip, out var address))
        {
            return AddressKeyPrefix + UnknownAddress;
        }

        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        if (address.AddressFamily != AddressFamily.InterNetworkV6)
        {
            return AddressKeyPrefix + address;
        }

        var bytes = address.GetAddressBytes();
        Array.Clear(bytes, AuthThrottleDefaults.Ipv6PrefixBits / BitsPerByte, bytes.Length - AuthThrottleDefaults.Ipv6PrefixBits / BitsPerByte);
        return AddressKeyPrefix + new IPAddress(bytes) + Ipv6PrefixSuffix;
    }
}
