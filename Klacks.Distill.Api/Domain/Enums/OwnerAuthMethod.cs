// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// How a session was signed in. <c>Password</c> is the password alone (the design calls it <c>LocalPassword</c>; only possible in the
/// local mode while no authenticator is set up); <c>PasswordTotp</c> the password with an authenticator code; <c>PasswordRecoveryCode</c>
/// the password with a one-time recovery code; <c>Passkey</c> a passkey of the owner (internet mode only). A later delivery appends the external accounts. Stored as a small
/// integer: append new values at the end, never renumber.
/// </summary>
public enum OwnerAuthMethod : short
{
    Password = 0,
    PasswordTotp = 1,
    PasswordRecoveryCode = 2,
    Passkey = 3,
}
