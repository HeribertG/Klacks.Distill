// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpStatus } from '../../domain/constants/http-status.constants';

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
export const SETUP_CODE_MAX_LENGTH = 64;
