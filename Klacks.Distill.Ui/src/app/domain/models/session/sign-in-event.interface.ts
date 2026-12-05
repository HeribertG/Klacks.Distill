// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * One row of the sign-in log as the API lists it: closed lists only, never a session id, a password, a code or a User-Agent.
 * @param occurredUtc - When the step happened (UTC)
 * @param kind - SignIn, Setup, PasswordChange, SignOut, DeviceSignOut, SignOutEverywhere, AddressLocked, PasswordPathLocked,
 *   RecoveryPathLocked, PasswordChangeLocked, SignInReset, TotpEnabled, TotpDisabled, RecoveryCodesRenewed, StepUp, StepUpLocked or
 *   SecondFactorRefused
 * @param outcome - Succeeded or Failed (a lock row is Failed)
 * @param method - How the step was proven: Password, PasswordTotp or PasswordRecoveryCode; null for sign-outs and the reset
 * @param ip - The client address of the step; null when unknown
 * @param platform - Device type: Unknown, IPhone, IPad, Android, Windows, MacOs or Linux
 * @param browser - Browser: Other, Safari, Chrome, Edge or Firefox
 * @param currentSession - True for the steps of the session of this browser
 */
export interface SignInEvent {
  readonly occurredUtc: string;
  readonly kind: string;
  readonly outcome: string;
  readonly method: string | null;
  readonly ip: string | null;
  readonly platform: string;
  readonly browser: string;
  readonly currentSession: boolean;
}
