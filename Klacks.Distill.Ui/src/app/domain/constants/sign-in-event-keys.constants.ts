// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export const SIGN_IN_EVENT_KIND_KEYS: Readonly<Record<string, string>> = {
  SignIn: 'profile.sign-ins.kind.sign-in',
  Setup: 'profile.sign-ins.kind.setup',
  PasswordChange: 'profile.sign-ins.kind.password-change',
  SignOut: 'profile.sign-ins.kind.sign-out',
  DeviceSignOut: 'profile.sign-ins.kind.device-sign-out',
  SignOutEverywhere: 'profile.sign-ins.kind.sign-out-everywhere',
  AddressLocked: 'profile.sign-ins.kind.address-locked',
  PasswordPathLocked: 'profile.sign-ins.kind.password-path-locked',
  RecoveryPathLocked: 'profile.sign-ins.kind.recovery-path-locked',
  PasswordChangeLocked: 'profile.sign-ins.kind.password-change-locked',
  SignInReset: 'profile.sign-ins.kind.sign-in-reset',
};

export const SIGN_IN_EVENT_KIND_FALLBACK_KEY = 'profile.sign-ins.kind.unknown';

export const SIGN_IN_EVENT_LOCK_KINDS: readonly string[] = ['AddressLocked', 'PasswordPathLocked', 'RecoveryPathLocked', 'PasswordChangeLocked'];

export const SIGN_IN_EVENT_OUTCOME_KINDS: readonly string[] = ['SignIn', 'Setup', 'PasswordChange'];

export const SIGN_IN_EVENT_FAILED = 'Failed';

export const SIGN_IN_EVENT_OUTCOME_KEYS: Readonly<Record<string, string>> = {
  Succeeded: 'profile.sign-ins.outcome.succeeded',
  Failed: 'profile.sign-ins.outcome.failed',
};

export const SIGN_IN_EVENTS_PAGE_SIZE = 10;

export const SIGN_IN_EVENTS_PAGE_LINKS = 3;
