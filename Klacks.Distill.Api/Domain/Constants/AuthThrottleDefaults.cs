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
/// <see cref="PasswordChangeLockMinutes"/> minutes. An IPv6 client counts by its first <see cref="Ipv6PrefixBits"/> bits. A key is at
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
    public const int Ipv6PrefixBits = 64;
    public const int KeyLength = 100;
}
