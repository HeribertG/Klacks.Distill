// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// Which rows of the sign-in log become a security alert to the owner (delivery L10). A successful step that opens Distill or changes a
/// way in: a sign-in by any method, the first setup, a password change, an authenticator set up or replaced or switched off, new
/// recovery codes, a passkey added or removed, every lock lifted, the reset on the server and "sign out everywhere". A lock that closes a
/// way for everybody: the password way and the recovery-code way (a lock of one address, of one session's password change or of one
/// session's step-up is no alert). A single failed attempt is never an alert. Locks are the one kind of alert somebody without access
/// can cause, so they are a group of their own with their own limit (<see cref="IsLock"/>).
/// </summary>
public static class SecurityAlertTriggers
{
    private static readonly HashSet<SignInEventKind> SucceededKinds =
    [
        SignInEventKind.SignIn,
        SignInEventKind.Setup,
        SignInEventKind.PasswordChange,
        SignInEventKind.SignOutEverywhere,
        SignInEventKind.SignInReset,
        SignInEventKind.TotpEnabled,
        SignInEventKind.TotpDisabled,
        SignInEventKind.RecoveryCodesRenewed,
        SignInEventKind.PasskeyAdded,
        SignInEventKind.PasskeyRemoved,
        SignInEventKind.LocksLifted,
    ];

    private static readonly HashSet<SignInEventKind> LockKinds =
    [
        SignInEventKind.PasswordPathLocked,
        SignInEventKind.RecoveryPathLocked,
    ];

    /// <param name="kind">What the row records</param>
    /// <param name="outcome">How the step ended</param>
    public static bool IsAlert(SignInEventKind kind, SignInEventOutcome outcome) =>
        LockKinds.Contains(kind) || (outcome == SignInEventOutcome.Succeeded && SucceededKinds.Contains(kind));

    /// <param name="kind">What the row records</param>
    public static bool IsLock(SignInEventKind kind) => LockKinds.Contains(kind);
}
