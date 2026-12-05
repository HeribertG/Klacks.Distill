// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// What a row of the sign-in log records, from a closed list (login design §9). <c>SignInReset</c> is written by the server script
/// <c>reset-password.ps1</c>, which lifts every lock. Stored as a small integer: append new values at the end, never renumber (the reset
/// script writes the number of <c>SignInReset</c>).
/// </summary>
public enum SignInEventKind : short
{
    SignIn = 0,
    Setup = 1,
    PasswordChange = 2,
    SignOut = 3,
    DeviceSignOut = 4,
    SignOutEverywhere = 5,
    AddressLocked = 6,
    PasswordPathLocked = 7,
    RecoveryPathLocked = 8,
    PasswordChangeLocked = 9,
    SignInReset = 10,
}
