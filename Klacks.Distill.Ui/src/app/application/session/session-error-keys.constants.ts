// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpStatus } from '../../domain/constants/http-status.constants';
import { PasskeyFailure } from '../../domain/models/session/passkey-failure.type';

export const SETUP_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.BAD_REQUEST]: 'setup.error.rules',
  [HttpStatus.CONFLICT]: 'setup.error.exists',
  [HttpStatus.FORBIDDEN]: 'setup.error.code-wrong',
  [HttpStatus.TOO_MANY_REQUESTS]: 'setup.error.code-blocked-unknown',
};

export const LOGIN_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.UNAUTHORIZED]: 'login.error.wrong',
  [HttpStatus.BAD_REQUEST]: 'login.error.empty',
  [HttpStatus.TOO_MANY_REQUESTS]: 'login.error.locked-unknown',
};

export const CHANGE_PASSWORD_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.UNPROCESSABLE_ENTITY]: 'change-password.error.current-wrong',
  [HttpStatus.BAD_REQUEST]: 'setup.error.rules',
  [HttpStatus.TOO_MANY_REQUESTS]: 'login.error.locked-unknown',
};

export const SIGN_OUT_ERROR_KEY = 'header.sign-out-failed';
export const LOCKED_WITH_WAIT_KEY = 'login.error.locked';
export const EMPTY_PASSWORD_KEY = 'login.error.empty';
export const PASSWORD_RULES_KEY = 'setup.error.rules';
export const PASSWORD_MISMATCH_KEY = 'setup.error.mismatch';
export const PASSWORD_BLANK_KEY = 'setup.error.blank';
export const SETUP_CODE_MISSING_KEY = 'setup.error.code-missing';
export const SETUP_CODE_BLOCKED_KEY = 'setup.error.code-blocked';
export const SETUP_EXISTS_KEY = 'setup.error.exists';
export const STEP_UP_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.UNPROCESSABLE_ENTITY]: 'step-up.error.wrong',
  [HttpStatus.BAD_REQUEST]: 'step-up.error.code-missing',
  [HttpStatus.TOO_MANY_REQUESTS]: 'login.error.locked-unknown',
};

export const TOTP_CONFIRM_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.UNPROCESSABLE_ENTITY]: 'second-factor.error.code-wrong',
  [HttpStatus.BAD_REQUEST]: 'second-factor.error.code-wrong',
  [HttpStatus.NOT_FOUND]: 'second-factor.error.expired',
};

/** Shown when a step-up was confirmed for a request with a one-time code: the code is used up, the next one must be typed. */
export const NEXT_CODE_AFTER_STEP_UP_KEY = 'second-factor.error.next-code';

export const TOTP_DISABLE_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.UNPROCESSABLE_ENTITY]: 'second-factor.error.code-wrong',
  [HttpStatus.BAD_REQUEST]: 'second-factor.error.code-wrong',
  [HttpStatus.CONFLICT]: 'second-factor.error.not-possible',
  [HttpStatus.TOO_MANY_REQUESTS]: 'login.error.locked-unknown',
};

export const SETUP_AUTHENTICATOR_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.UNPROCESSABLE_ENTITY]: 'setup.error.totp-wrong',
  [HttpStatus.BAD_REQUEST]: 'setup.error.totp-wrong',
  [HttpStatus.CONFLICT]: 'setup.error.totp-expired',
  [HttpStatus.NOT_FOUND]: 'setup.error.exists',
  [HttpStatus.FORBIDDEN]: 'setup.error.code-wrong',
  [HttpStatus.TOO_MANY_REQUESTS]: 'setup.error.code-blocked-unknown',
};

export const SETUP_PASSKEY_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.BAD_REQUEST]: 'passkey.error.label',
  [HttpStatus.UNPROCESSABLE_ENTITY]: 'setup.error.passkey-refused',
  [HttpStatus.CONFLICT]: 'setup.error.passkey-expired',
  [HttpStatus.NOT_FOUND]: 'setup.error.exists',
  [HttpStatus.FORBIDDEN]: 'setup.error.code-wrong',
  [HttpStatus.TOO_MANY_REQUESTS]: 'setup.error.code-blocked-unknown',
};

export const LOGIN_WITH_CODE_WRONG_KEY = 'login.error.wrong-with-code';
export const CODE_MISSING_KEY = 'second-factor.error.code-missing';
export const CANCEL_WITH_CODE_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.BAD_REQUEST]: CODE_MISSING_KEY,
  [HttpStatus.CONFLICT]: 'login.cancel-pending.not-possible',
  [HttpStatus.UNPROCESSABLE_ENTITY]: 'login.cancel-pending.wrong',
};
export const SECOND_FACTOR_LOAD_ERROR_KEY = 'second-factor.error.load';

export const PASSKEY_FAILURE_KEYS: Readonly<Record<PasskeyFailure, string>> = {
  cancelled: 'passkey.error.cancelled',
  unsupported: 'passkey.error.unsupported',
  known: 'passkey.error.known',
  failed: 'passkey.error.failed',
};

export const PASSKEY_SIGN_IN_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.UNAUTHORIZED]: 'passkey.error.refused',
  [HttpStatus.NOT_FOUND]: 'passkey.error.unavailable',
  [HttpStatus.TOO_MANY_REQUESTS]: 'login.error.locked-unknown',
};

export const PASSKEY_STEP_UP_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.UNPROCESSABLE_ENTITY]: 'passkey.error.refused',
  [HttpStatus.NOT_FOUND]: 'passkey.error.none',
  [HttpStatus.TOO_MANY_REQUESTS]: 'login.error.locked-unknown',
};

export const PASSKEY_CHANGE_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.BAD_REQUEST]: 'passkey.error.label',
  [HttpStatus.UNPROCESSABLE_ENTITY]: 'passkey.error.refused',
  [HttpStatus.CONFLICT]: 'passkey.error.limit',
  [HttpStatus.NOT_FOUND]: 'passkey.error.gone',
};

export const PASSKEY_REMOVE_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  ...PASSKEY_CHANGE_ERROR_KEYS,
  [HttpStatus.CONFLICT]: 'profile.passkeys.error-last-way-in',
};

export const PASSKEYS_LOAD_ERROR_KEY = 'passkey.error.load';
export const LOCKS_LIFT_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.FORBIDDEN]: 'passkey.error.lift',
  [HttpStatus.CONFLICT]: 'passkey.error.lift-recovery',
};
