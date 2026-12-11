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
/// way (sign-in with the password, alone or with the authenticator code) counts on <c>pw:global</c> and the address counter
/// <c>pw:ip:&lt;prefix&gt;</c>; every attempt on the recovery-code way counts on <c>pw:global</c> too (a right password like a wrong
/// one, so its lock tells nothing), and that way is refused while <c>pw:global</c> is locked, so the whole password way cannot be bypassed by guessing passwords on the recovery-code way; the password change of a signed-in session on <c>pwchange:session:&lt;id&gt;</c> alone, so a locked
/// password way never keeps the owner from changing the password. The whole password way escalates only in the internet mode; in the
/// local mode (one computer, no stranger can reach it) its lock is a fixed one. The recovery-code way (password with a recovery code)
/// counts every attempt on its own address counter <c>rc:ip:&lt;prefix&gt;</c> (never on <c>pw:ip:</c>) and only an attempt with a right
/// password and a wrong code on <c>rc:global</c>
/// (<see cref="RecoveryPath"/>); an attempt with a wrong password counts on <c>rc:shadow</c> instead (<see cref="RecoveryPathShadow"/>,
/// which never locks), so both do the same work. The step-up of a signed-in session counts on <c>stepup:session:&lt;id&gt;</c>. The passkey way (sign-in
/// and step-up by passkey) counts failed assertions on its own address counter <c>pk:ip:&lt;prefix&gt;</c> only: a passkey cannot be
/// guessed, and a whole-way counter would let a stranger lock the main way in (login design B9); no lock of another way ever closes it.
/// The anonymous cancel of the recovery way counts on <c>cx:ip:&lt;prefix&gt;</c> only; its lock closes nothing else.
/// External accounts count on nothing. The address is the one the server knows (after the trusted proxy): IPv4 as it is,
/// IPv6 cut to its /64 network (one subscriber), for the anonymous cancel to its /48 network (one site: it has no whole-way counter,
/// so a guesser with a /48 must not get 65536 buckets); an unknown or unreadable address counts in one shared bucket, never in none.
/// </summary>
public static class AuthThrottleCounters
{
    public const string PasswordPathKey = "pw:global";
    public const string AddressKeyPrefix = "pw:ip:";
    public const string UnknownAddress = "unknown";
    public const string PasswordChangeKeyPrefix = "pwchange:session:";
    public const string RecoveryPathKey = "rc:global";
    public const string RecoveryPathShadowKey = "rc:shadow";
    public const string RecoveryAddressKeyPrefix = "rc:ip:";
    public const string StepUpKeyPrefix = "stepup:session:";
    public const string PasskeyAddressKeyPrefix = "pk:ip:";
    public const string CancelAddressKeyPrefix = "cx:ip:";

    private const int BitsPerByte = 8;
    private const string PrefixLengthSeparator = "/";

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

    public static AuthThrottlePolicy LocalPasswordPathPolicy { get; } = new(
        AuthThrottleDefaults.PasswordPathMaxFailures,
        TimeSpan.FromHours(AuthThrottleDefaults.PasswordPathWindowHours),
        TimeSpan.FromMinutes(AuthThrottleDefaults.PasswordPathFirstLockMinutes),
        TimeSpan.FromMinutes(AuthThrottleDefaults.PasswordPathFirstLockMinutes),
        false);

    public static AuthThrottlePolicy PasswordChangePolicy { get; } = new(
        AuthThrottleDefaults.PasswordChangeMaxFailures,
        TimeSpan.FromMinutes(AuthThrottleDefaults.PasswordChangeWindowMinutes),
        TimeSpan.FromMinutes(AuthThrottleDefaults.PasswordChangeLockMinutes),
        TimeSpan.FromMinutes(AuthThrottleDefaults.PasswordChangeLockMinutes),
        false);

    public static AuthThrottlePolicy RecoveryPathPolicy { get; } = new(
        AuthThrottleDefaults.RecoveryPathMaxFailures,
        TimeSpan.FromHours(AuthThrottleDefaults.RecoveryPathWindowHours),
        TimeSpan.FromHours(AuthThrottleDefaults.RecoveryPathLockHours),
        TimeSpan.FromHours(AuthThrottleDefaults.RecoveryPathLockHours),
        false);

    public static AuthThrottlePolicy RecoveryPathShadowPolicy { get; } = new(
        int.MaxValue,
        TimeSpan.FromHours(AuthThrottleDefaults.RecoveryPathWindowHours),
        TimeSpan.Zero,
        TimeSpan.Zero,
        false);

    public static AuthThrottlePolicy StepUpPolicy { get; } = new(
        AuthThrottleDefaults.StepUpMaxFailures,
        TimeSpan.FromMinutes(AuthThrottleDefaults.StepUpWindowMinutes),
        TimeSpan.FromMinutes(AuthThrottleDefaults.StepUpLockMinutes),
        TimeSpan.FromMinutes(AuthThrottleDefaults.StepUpLockMinutes),
        false);

    /// <summary>
    /// The whole recovery-code way; counted only behind a right password and read behind every password check (a wrong password counts
    /// on <see cref="RecoveryPathShadow"/> instead), so its lock does not tell whether a password was right and a refused attempt
    /// does the same work for both, apart from the one attempt that sets the lock.
    /// </summary>
    public static AuthThrottleCounter RecoveryPath { get; } = new(RecoveryPathKey, RecoveryPathPolicy, AuthThrottleScope.RecoveryPath);

    /// <summary>
    /// The shadow of <see cref="RecoveryPath"/>: an attempt on the recovery-code way with a wrong password counts here, so it does the
    /// same work as one with a right password, which counts on <see cref="RecoveryPath"/>. It never locks and nothing is decided by it;
    /// its row is swept like any other.
    /// </summary>
    public static AuthThrottleCounter RecoveryPathShadow { get; } = new(RecoveryPathShadowKey, RecoveryPathShadowPolicy, AuthThrottleScope.RecoveryPath);

    /// <summary>The longest window of any counter: a row whose window began earlier and that holds no lock is stale.</summary>
    public static TimeSpan LongestWindow { get; } = new[]
    {
        AddressPolicy.Window, PasswordPathPolicy.Window, LocalPasswordPathPolicy.Window, PasswordChangePolicy.Window,
        RecoveryPathPolicy.Window, RecoveryPathShadowPolicy.Window, StepUpPolicy.Window,
    }.Max();

    /// <param name="ip">The client address of the attempt, or null when the server does not know it</param>
    /// <param name="mode">The deployment mode: the whole password way escalates only in the internet mode</param>
    public static IReadOnlyList<AuthThrottleCounter> ForPassword(string? ip, DeploymentMode mode) =>
    [
        PasswordPath(mode),
        new(AddressKey(ip), AddressPolicy, AuthThrottleScope.Address),
    ];

    /// <param name="mode">The deployment mode: the whole password way escalates only in the internet mode</param>
    /// <returns>The whole password way alone; the recovery-code way counts every attempt on it</returns>
    public static IReadOnlyList<AuthThrottleCounter> ForPasswordPath(DeploymentMode mode) => [PasswordPath(mode)];

    /// <param name="sessionId">The session that asks for the change</param>
    public static IReadOnlyList<AuthThrottleCounter> ForPasswordChange(Guid sessionId) =>
    [
        new(PasswordChangeKeyPrefix + sessionId.ToString("N", CultureInfo.InvariantCulture), PasswordChangePolicy, AuthThrottleScope.PasswordChange),
    ];

    /// <param name="ip">The client address of the attempt, or null when the server does not know it</param>
    /// <returns>The address counter of the recovery-code way; <see cref="RecoveryPath"/> is checked and counted separately</returns>
    public static AuthThrottleCounter ForRecoveryAddress(string? ip) =>
        new(AddressKey(ip, RecoveryAddressKeyPrefix), AddressPolicy, AuthThrottleScope.RecoveryAddress);

    /// <param name="sessionId">The session that asks for the step-up (or another check of its second factor)</param>
    public static IReadOnlyList<AuthThrottleCounter> ForStepUp(Guid sessionId) =>
    [
        new(StepUpKeyPrefix + sessionId.ToString("N", CultureInfo.InvariantCulture), StepUpPolicy, AuthThrottleScope.StepUp),
    ];

    /// <param name="ip">The client address of the attempt, or null when the server does not know it</param>
    /// <returns>The one counter of the passkey way: its own address counter</returns>
    public static IReadOnlyList<AuthThrottleCounter> ForPasskey(string? ip) =>
    [
        new(AddressKey(ip, PasskeyAddressKeyPrefix), AddressPolicy, AuthThrottleScope.PasskeyAddress),
    ];

    /// <param name="ip">The client address of the attempt, or null when the server does not know it</param>
    /// <returns>The one counter of the anonymous cancel of the recovery way: its own address counter (no lock for everybody, so a
    /// stranger cannot keep the owner's way back shut)</returns>
    public static IReadOnlyList<AuthThrottleCounter> ForCancel(string? ip) =>
    [
        new(AddressKey(ip, CancelAddressKeyPrefix, AuthThrottleDefaults.CancelIpv6PrefixBits), AddressPolicy, AuthThrottleScope.CancelAddress),
    ];

    private static AuthThrottleCounter PasswordPath(DeploymentMode mode) =>
        new(PasswordPathKey, mode == DeploymentMode.Internet ? PasswordPathPolicy : LocalPasswordPathPolicy, AuthThrottleScope.PasswordPath);

    /// <param name="ip">The client address, or null when the server does not know it</param>
    /// <param name="prefix">The key prefix of the way</param>
    /// <param name="ipv6PrefixBits">How many leading bits of an IPv6 address name its bucket (a multiple of 8)</param>
    public static string AddressKey(string? ip, string prefix = AddressKeyPrefix, int ipv6PrefixBits = AuthThrottleDefaults.Ipv6PrefixBits)
    {
        if (ip is null || !IPAddress.TryParse(ip, out var address))
        {
            return prefix + UnknownAddress;
        }

        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        if (address.AddressFamily != AddressFamily.InterNetworkV6)
        {
            return prefix + address;
        }

        var bytes = address.GetAddressBytes();
        var kept = ipv6PrefixBits / BitsPerByte;
        Array.Clear(bytes, kept, bytes.Length - kept);
        return prefix + new IPAddress(bytes) + PrefixLengthSeparator + ipv6PrefixBits.ToString(CultureInfo.InvariantCulture);
    }
}
