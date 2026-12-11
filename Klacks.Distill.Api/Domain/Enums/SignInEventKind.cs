// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// What a row of the sign-in log records, from a closed list (login design §9). <c>SignInReset</c> is written by the server script
/// <c>reset-password.ps1</c>, which lifts every lock. <c>SecondFactorRefused</c> is a sign-in whose password was right and whose
/// authenticator or recovery code was wrong (the answer to the caller does not tell the two apart, the owner's log does).
/// <c>TotpEnabled</c> covers a first set-up and a replacement, <c>StepUp</c> the renewal of the freshness of a session, <c>StepUpLocked</c>
/// the lock of its counter. <c>PasskeyAdded</c> and <c>PasskeyRemoved</c> record the registration and removal of a passkey (a passkey sign-in is a <c>SignIn</c> with the method <c>Passkey</c>), <c>LocksLifted</c> the lifting of every lock of the brake by the owner after a passkey step-up. <c>NotificationRecipientChanged</c> and <c>NotificationRecipientRemoved</c> record that the bot or the chat of the owner's notifications was replaced or removed (written before the change, so the alert still reaches the old recipient). <c>LlmProviderEndpointChanged</c> records an AI provider added with its own address or an address of a provider changed: the notes are sent there from then on. <c>PendingChangesCancelled</c> records that a sign-in the restriction of the recovery way does not cover (or the owner in such a session) cancelled the announced changes, removed the passkeys still in their wait and ended the restricted sessions. Stored as a small integer: append new values at the end, never renumber (the reset
/// script writes the number of <c>SignInReset</c>).
/// <c>PrivateDestinationsChanged</c> records that the list of approved private destinations of the internet mode was changed (an
/// entry added, changed or removed).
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
    TotpEnabled = 11,
    TotpDisabled = 12,
    RecoveryCodesRenewed = 13,
    StepUp = 14,
    StepUpLocked = 15,
    SecondFactorRefused = 16,
    PasskeyAdded = 17,
    PasskeyRemoved = 18,
    LocksLifted = 19,
    NotificationRecipientChanged = 20,
    NotificationRecipientRemoved = 21,
    LlmProviderEndpointChanged = 22,
    PendingChangesCancelled = 23,
    PrivateDestinationsChanged = 24,
}
