// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpStatus } from '../../domain/constants/http-status.constants';

export const MICROSOFT_START_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.BAD_REQUEST]: 'device-code.error.invalid',
  [HttpStatus.CONFLICT]: 'device-code.error.not-configured',
  [HttpStatus.PRECONDITION_FAILED]: 'device-code.error.app-rejected',
  [HttpStatus.UNPROCESSABLE_ENTITY]: 'device-code.error.exists',
  [HttpStatus.TOO_MANY_REQUESTS]: 'device-code.error.too-many',
  [HttpStatus.BAD_GATEWAY]: 'device-code.error.microsoft-unavailable',
};

export const MICROSOFT_RENEW_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.BAD_REQUEST]: 'device-code.error.not-microsoft',
  [HttpStatus.NOT_FOUND]: 'device-code.error.account-gone',
  [HttpStatus.CONFLICT]: 'device-code.error.not-configured',
  [HttpStatus.PRECONDITION_FAILED]: 'device-code.error.app-rejected',
  [HttpStatus.TOO_MANY_REQUESTS]: 'device-code.error.too-many',
  [HttpStatus.BAD_GATEWAY]: 'device-code.error.microsoft-unavailable',
};

export const MICROSOFT_COMPLETE_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.NOT_FOUND]: 'device-code.error.ended',
  [HttpStatus.CONFLICT]: 'device-code.error.declined',
  [HttpStatus.GONE]: 'device-code.error.expired',
  [HttpStatus.PRECONDITION_FAILED]: 'device-code.error.app-rejected',
  [HttpStatus.UNPROCESSABLE_ENTITY]: 'device-code.error.exists',
  [HttpStatus.FAILED_DEPENDENCY]: 'device-code.error.mailbox-refused',
  [HttpStatus.BAD_GATEWAY]: 'device-code.error.microsoft-failed',
};

export const MICROSOFT_OPEN_LINKS_START_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  ...MICROSOFT_RENEW_ERROR_KEYS,
  [HttpStatus.FAILED_DEPENDENCY]: 'device-code.error.mailbox-needs-sign-in',
};

export const MICROSOFT_OPEN_LINKS_COMPLETE_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  ...MICROSOFT_COMPLETE_ERROR_KEYS,
  [HttpStatus.UNPROCESSABLE_ENTITY]: 'device-code.error.open-links-not-verified',
};

export const DEVICE_CODE_RESTARTABLE_KEYS: readonly string[] = [
  'device-code.error.declined',
  'device-code.error.ended',
  'device-code.error.expired',
  'device-code.error.mailbox-refused',
  'device-code.error.open-links-not-verified',
  'device-code.error.microsoft-failed',
  'device-code.error.microsoft-unavailable',
  'device-code.error.start-invalid',
  'device-code.error.too-many',
  'errors.generic',
  'errors.unreachable',
];

export const DEVICE_CODE_DONE_KEY = 'device-code.status.done';
export const DEVICE_CODE_OPEN_LINKS_DONE_KEY = 'device-code.status.open-links-done';
export const DEVICE_CODE_DONE_UNVERIFIED_KEY = 'device-code.status.done-unverified';
export const DEVICE_CODE_EXPIRED_KEY = 'device-code.error.expired';
export const DEVICE_CODE_START_INVALID_KEY = 'device-code.error.start-invalid';
export const DEVICE_CODE_CONNECTION_LOST_KEY = 'device-code.status.connection-lost';
export const DEVICE_CODE_SERVER_ERROR_KEY = 'device-code.status.server-error';
