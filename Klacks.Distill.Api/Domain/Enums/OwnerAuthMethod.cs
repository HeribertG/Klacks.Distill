// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// How a session was signed in. <c>Password</c> is the password alone (the design calls it <c>LocalPassword</c>); later deliveries
/// append the password with an authenticator code or a recovery code, the passkey and the external accounts. Stored as a small
/// integer: append new values at the end, never renumber.
/// </summary>
public enum OwnerAuthMethod : short
{
    Password = 0,
}
