// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Constants;

/// <summary>
/// The numbers of the persistent sign-in brake (login design §7.2). Per client address on the password ways:
/// <see cref="AddressMaxFailures"/> failures within <see cref="AddressWindowMinutes"/> minutes lock that address for
/// <see cref="AddressLockMinutes"/> minutes. The password way as a whole: <see cref="PasswordPathMaxFailures"/> failures within
/// <see cref="PasswordPathWindowHours"/> hours lock it for <see cref="PasswordPathFirstLockMinutes"/> minutes; in the internet mode every
/// further failure then locks it again at once for twice as long, at most <see cref="PasswordPathMaxLockHours"/> hours, until a successful
/// sign-in on that way or a reset (the local mode keeps the fixed lock). The password change of one session:
/// <see cref="PasswordChangeMaxFailures"/> wrong current passwords within <see cref="PasswordChangeWindowMinutes"/> minutes lock it for
/// <see cref="PasswordChangeLockMinutes"/> minutes. The recovery-code way counts per address with the address numbers above (its own
/// counter) and as a whole: <see cref="RecoveryPathMaxFailures"/> wrong codes behind a right password within
/// <see cref="RecoveryPathWindowHours"/> hours lock it for <see cref="RecoveryPathLockHours"/> hour. The step-up of one session:
/// <see cref="StepUpMaxFailures"/> failures within <see cref="StepUpWindowMinutes"/> minutes lock it for <see cref="StepUpLockMinutes"/>
/// minutes. The anonymous cancel of the recovery way with an authenticator code counts per address only, like the sign-in: a lock for
/// everybody would let a stranger keep the owner's way back shut, while a guessed code only cancels. An IPv6 client counts by its first <see cref="Ipv6PrefixBits"/> bits, on the anonymous cancel by its first
/// <see cref="CancelIpv6PrefixBits"/> bits (one site usually gets a /48, so a guesser cannot spread over 65536 subscriber networks). A key is at
/// most <see cref="KeyLength"/> characters. Rows without a lock, without a running window and without a lock level are deleted by the
/// sweep.
/// </summary>
public static class AuthThrottleDefaults
{
    public const int AddressMaxFailures = 5;
    public const int AddressWindowMinutes = 15;
    public const int AddressLockMinutes = 15;
    public const int PasswordPathMaxFailures = 10;
    public const int PasswordPathWindowHours = 24;
    public const int PasswordPathFirstLockMinutes = 15;
    public const int PasswordPathMaxLockHours = 24;
    public const int PasswordChangeMaxFailures = 5;
    public const int PasswordChangeWindowMinutes = 15;
    public const int PasswordChangeLockMinutes = 15;
    public const int RecoveryPathMaxFailures = 10;
    public const int RecoveryPathWindowHours = 24;
    public const int RecoveryPathLockHours = 1;
    public const int StepUpMaxFailures = 5;
    public const int StepUpWindowMinutes = 15;
    public const int StepUpLockMinutes = 15;
    public const int Ipv6PrefixBits = 64;
    public const int CancelIpv6PrefixBits = 48;
    public const int KeyLength = 100;
}
