// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpStatus } from '../../domain/constants/http-status.constants';
import { MAILBOX_GONE_KEY } from '../mailboxes/mailbox-text-keys.constants';

export const MISSKEY_RATE_LIMITED_KEY = 'misskey-add.error.rate-limited';
export const MISSKEY_RATE_LIMITED_WAIT_KEY = 'misskey-add.error.rate-limited-wait';
export const MISSKEY_START_INVALID_KEY = 'misskey-add.error.start-invalid';
export const MISSKEY_CONNECTION_LOST_KEY = 'misskey-add.status.connection-lost';
export const MISSKEY_SERVER_ERROR_KEY = 'misskey-add.status.server-error';
export const MISSKEY_EXPIRED_KEY = 'misskey-add.state.expired';
export const MISSKEY_FAILED_KEY = 'misskey-add.state.failed';

export const MISSKEY_START_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.BAD_REQUEST]: 'misskey-add.error.invalid',
  [HttpStatus.PAYLOAD_TOO_LARGE]: 'misskey-add.error.invalid',
  [HttpStatus.CONFLICT]: 'misskey-add.error.too-many',
  [HttpStatus.BAD_GATEWAY]: 'misskey-add.error.unreachable',
};

export const MISSKEY_RENEW_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  ...MISSKEY_START_ERROR_KEYS,
  [HttpStatus.NOT_FOUND]: MAILBOX_GONE_KEY,
  [HttpStatus.CONFLICT]: 'misskey-add.error.renew-conflict',
};

export const MISSKEY_REASON_KEYS: Readonly<Record<string, string>> = {
  notMisskey: 'misskey-add.error.not-misskey',
  tooOld: 'misskey-add.error.too-old',
};

const WRONG_ACCOUNT_KEY = 'misskey-add.state.wrong-account';
const MISSING_PERMISSION_KEY = 'misskey-add.state.missing-permission';

export const MISSKEY_STATE_KEYS: Readonly<Record<string, string>> = {
  expired: MISSKEY_EXPIRED_KEY,
  alreadyExists: 'misskey-add.state.already-exists',
  wrongAccount: WRONG_ACCOUNT_KEY,
  missingPermission: MISSING_PERMISSION_KEY,
  failed: MISSKEY_FAILED_KEY,
};

export const MISSKEY_RESTARTABLE_KEYS: readonly string[] = [MISSKEY_EXPIRED_KEY, WRONG_ACCOUNT_KEY, MISSING_PERMISSION_KEY, MISSKEY_FAILED_KEY];
