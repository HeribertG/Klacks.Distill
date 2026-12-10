// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The translation keys the extension's pages pick at run time: the state line and the next step of each view (one set for the manage
 * page, one for the popup), the confirmations and titles of the manage page, the prefix of a service label, the text for each refusal
 * word of the service worker or the Distill server, and the text for what filling the current tab led to. An unknown refusal word gets
 * the general failure text, an unknown or missing fill outcome the text for a refused fill.
 * @param error - The refusal word of an answer, if any
 * @param outcome - The fill outcome of an answer, if any
 */
import type { VaultView } from './vault-view.type.js';

export const STATE_TEXT_KEYS: Readonly<Record<VaultView, string>> = {
  unpaired: 'stateUnpaired',
  'pairing-invalid': 'statePairingInvalid',
  'no-vault': 'stateNoVault',
  locked: 'stateLocked',
  unlocked: 'stateUnlocked',
};

export const MANAGE_NEXT_TEXT_KEYS: Readonly<Record<VaultView, string>> = {
  unpaired: 'nextUnpaired',
  'pairing-invalid': 'nextPairingInvalid',
  'no-vault': 'nextNoVault',
  locked: 'nextLocked',
  unlocked: 'nextUnlocked',
};

export const POPUP_NEXT_TEXT_KEYS: Readonly<Record<VaultView, string>> = {
  unpaired: 'popupNextUnpaired',
  'pairing-invalid': 'popupNextPairingInvalid',
  'no-vault': 'popupNextNoVault',
  locked: 'popupNextLocked',
  unlocked: 'popupNextUnlocked',
};

export const MANAGE_TEXT_KEYS = {
  addEntry: 'addEntry',
  editEntry: 'editEntry',
  entrySaved: 'entrySaved',
  entryDeleted: 'entryDeleted',
  deleteQuestion: 'deleteQuestion',
  entryUnreadable: 'entryUnreadable',
  passwordChanged: 'passwordChanged',
  vaultCreated: 'vaultCreated',
  paired: 'pairedDone',
  forgotten: 'forgottenDone',
  locked: 'lockedDone',
  showPassword: 'showPassword',
  hidePassword: 'hidePassword',
} as const;

export const SERVICE_TEXT_PREFIX = 'service_';
export const FAILED_TEXT_KEY = 'errorFailed';

export const ERROR_TEXT_KEYS: Readonly<Record<string, string>> = {
  network: 'errorNetwork',
  unauthorized: 'errorUnauthorized',
  'pairing-invalid': 'errorUnauthorized',
  'not-paired': 'errorUnauthorized',
  conflict: 'errorConflict',
  VersionConflict: 'errorConflict',
  'needs-unlock': 'errorConflict',
  locked: 'errorConflict',
  invalid: 'errorInvalid',
  'invalid-entry': 'errorInvalid',
  'duplicate-entry': 'errorDuplicate',
  'password-required': 'errorPasswordRequired',
  'invalid-message': 'errorInvalid',
  'invalid-address': 'errorAddress',
  'missing-permission': 'errorPermission',
  'wrong-password': 'errorWrongPassword',
  'password-too-short': 'passwordTooShort',
  CodeInvalid: 'errorCodeInvalid',
  TooManyDevices: 'errorTooManyDevices',
  TooManyEntries: 'errorTooManyEntries',
  ServiceKeyTaken: 'errorServiceTaken',
};

export const REFUSED_OUTCOME_TEXT_KEY = 'badgeRefused';
export const OUTCOME_TEXT_KEYS: Readonly<Record<string, string>> = {
  filled: 'badgeFilled',
  'username-only': 'badgeFilled',
  locked: 'badgeLocked',
  'no-entry': 'fillNoEntry',
  'wrong-address': 'fillWrongAddress',
  'no-form': 'fillNoForm',
  refused: 'fillForeignForm',
  'not-allowed': 'fillNotAllowed',
};

export function outcomeTextKey(outcome: string | undefined): string {
  const known = outcome !== undefined && Object.hasOwn(OUTCOME_TEXT_KEYS, outcome);
  return known ? (OUTCOME_TEXT_KEYS[outcome] ?? REFUSED_OUTCOME_TEXT_KEY) : REFUSED_OUTCOME_TEXT_KEY;
}

export function errorTextKey(error: string | undefined): string {
  return error !== undefined && Object.hasOwn(ERROR_TEXT_KEYS, error) ? (ERROR_TEXT_KEYS[error] ?? FAILED_TEXT_KEY) : FAILED_TEXT_KEY;
}
