// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// What one counter of the persistent sign-in brake protects (login design §7.2): one client address on the password ways, the
/// password way as a whole, the password change of one session, one client address on the recovery-code way, the recovery-code way as a
/// whole, the step-up of one session, or one client address on the passkey way (sign-in and step-up by passkey). A lock of one scope never closes a way that does not count on it.
/// </summary>
public enum AuthThrottleScope
{
    Address,
    PasswordPath,
    PasswordChange,
    RecoveryAddress,
    RecoveryPath,
    StepUp,
    PasskeyAddress,
    CancelAddress,
}
