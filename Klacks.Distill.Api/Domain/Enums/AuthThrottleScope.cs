// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// What one counter of the persistent sign-in brake protects (login design §7.2): one client address on the password ways, the
/// password way as a whole, the recovery-code way as a whole, or the password change of one session. A lock of one scope never closes
/// a way that does not count on it.
/// </summary>
public enum AuthThrottleScope
{
    Address,
    PasswordPath,
    RecoveryPath,
    PasswordChange,
}
