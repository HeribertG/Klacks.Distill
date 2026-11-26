// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// Brute-force brake of the owner sign-in: after <see cref="MaxFailedAttempts"/> counted failures every attempt is refused for
/// <see cref="LockoutMinutes"/>, also one with the right password.
/// </summary>
public static class LoginThrottleDefaults
{
    public const int MaxFailedAttempts = 5;
    public const int LockoutMinutes = 5;
}
