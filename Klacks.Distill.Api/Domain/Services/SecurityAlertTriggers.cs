// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// Which rows of the sign-in log become a security alert to the owner (delivery L10). A successful step that opens Distill or changes a
/// way in: a sign-in by any method, the first setup, a password change, an authenticator set up or replaced or switched off, new
/// recovery codes, a passkey added or removed, every lock lifted, the reset on the server, "sign out everywhere" and the replacement or removal of the notification recipient and an AI provider address set or changed (where the messages go) and a change of the list of approved private destinations (where the
/// internet mode may connect inside a private network). A lock that closes a
/// way for everybody: the password way and the recovery-code way (a lock of one address, of one session's password change or of one
/// session's step-up is no alert). A single failed attempt is never an alert. Locks are the one kind of alert somebody without access
/// can cause, so they are a group of their own with their own limit (<see cref="IsLock"/>). A protected change announced by a
/// restricted session (outcome <see cref="SignInEventOutcome.Announced"/>) is an alert too; announcements, new passkeys and sign-ins with
/// a recovery code are never folded into a summary (<see cref="IsRecoveryWay"/>), and so are the reminders of what still waits
/// (outcome <see cref="SignInEventOutcome.Reminder"/>) and every cancel of that way.
/// </summary>
public static class SecurityAlertTriggers
{
    private static readonly SignInEventKind[] SucceededKindList =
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
        SignInEventKind.NotificationRecipientChanged,
        SignInEventKind.NotificationRecipientRemoved,
        SignInEventKind.LlmProviderEndpointChanged,
        SignInEventKind.PendingChangesCancelled,
        SignInEventKind.PrivateDestinationsChanged,
    ];

    private static readonly SignInEventKind[] LockKindList =
    [
        SignInEventKind.PasswordPathLocked,
        SignInEventKind.RecoveryPathLocked,
    ];

    private static readonly SignInEventKind[] AnnouncedKindList =
    [
        SignInEventKind.PasswordChange,
        SignInEventKind.TotpEnabled,
        SignInEventKind.TotpDisabled,
        SignInEventKind.RecoveryCodesRenewed,
        SignInEventKind.PasskeyRemoved,
    ];

    private static readonly SignInEventKind[] WaitingKindList = [.. AnnouncedKindList, SignInEventKind.PasskeyAdded];

    private static readonly HashSet<SignInEventKind> WaitingKinds = [.. WaitingKindList];

    private static readonly HashSet<SignInEventKind> SucceededKinds = [.. SucceededKindList];

    private static readonly HashSet<SignInEventKind> AnnouncedKinds = [.. AnnouncedKindList];

    private static readonly HashSet<SignInEventKind> LockKinds = [.. LockKindList];

    /// <summary>The kinds that are an alert when they succeeded (for a query that filters in the database).</summary>
    public static IReadOnlyList<SignInEventKind> AlertWhenSucceeded => SucceededKindList;

    /// <summary>The kinds that are an alert when they were announced by a restricted session.</summary>
    public static IReadOnlyList<SignInEventKind> AlertWhenAnnounced => AnnouncedKindList;

    /// <summary>The kinds that can wait on the recovery way (the announced changes and a passkey added there): the kinds of a pending
    /// change, and of a reminder.</summary>
    public static IReadOnlyList<SignInEventKind> Waiting => WaitingKindList;

    /// <summary>The kinds that are an alert whatever the outcome (the locks for everybody).</summary>
    public static IReadOnlyList<SignInEventKind> AlertAlways => LockKindList;

    /// <param name="kind">What the row records</param>
    /// <param name="outcome">How the step ended</param>
    public static bool IsAlert(SignInEventKind kind, SignInEventOutcome outcome) =>
        LockKinds.Contains(kind)
        || (outcome == SignInEventOutcome.Succeeded && SucceededKinds.Contains(kind))
        || (outcome == SignInEventOutcome.Announced && AnnouncedKinds.Contains(kind))
        || (outcome == SignInEventOutcome.Reminder && WaitingKinds.Contains(kind));

    /// <param name="kind">What the row records</param>
    public static bool IsLock(SignInEventKind kind) => LockKinds.Contains(kind);

    /// <summary>An alert of the recovery way, which is never folded into a summary: an announced change, a new passkey, a sign-in with a
    /// recovery code.</summary>
    /// <param name="kind">What the row records</param>
    /// <param name="outcome">How the step ended</param>
    /// <param name="method">The method of the row</param>
    public static bool IsRecoveryWay(SignInEventKind kind, SignInEventOutcome outcome, OwnerAuthMethod? method) =>
        outcome is SignInEventOutcome.Announced or SignInEventOutcome.Reminder
        || kind is SignInEventKind.PasskeyAdded or SignInEventKind.PendingChangesCancelled
        || (kind == SignInEventKind.SignIn && method == OwnerAuthMethod.PasswordRecoveryCode);

    /// <summary>The replacement or removal of the notification recipient, which has a limit of its own.</summary>
    /// <param name="kind">What the row records</param>
    public static bool IsRecipientChange(SignInEventKind kind) =>
        kind is SignInEventKind.NotificationRecipientChanged or SignInEventKind.NotificationRecipientRemoved;
}
