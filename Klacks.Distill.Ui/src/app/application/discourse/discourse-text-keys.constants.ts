// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpStatus } from '../../domain/constants/http-status.constants';
import { MAILBOX_GONE_KEY } from '../mailboxes/mailbox-text-keys.constants';

export const DISCOURSE_RATE_LIMITED_KEY = 'discourse-add.error.rate-limited';
export const DISCOURSE_RATE_LIMITED_WAIT_KEY = 'discourse-add.error.rate-limited-wait';
export const DISCOURSE_START_INVALID_KEY = 'discourse-add.error.start-invalid';
export const DISCOURSE_CONNECTION_LOST_KEY = 'discourse-add.status.connection-lost';
export const DISCOURSE_SERVER_ERROR_KEY = 'discourse-add.status.server-error';
export const DISCOURSE_EXPIRED_KEY = 'discourse-add.state.expired';
export const DISCOURSE_FAILED_KEY = 'discourse-add.state.failed';

export const DISCOURSE_START_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.BAD_REQUEST]: 'discourse-add.error.invalid',
  [HttpStatus.PAYLOAD_TOO_LARGE]: 'discourse-add.error.invalid',
  [HttpStatus.CONFLICT]: 'discourse-add.error.too-many',
  [HttpStatus.BAD_GATEWAY]: 'discourse-add.error.unreachable',
};

export const DISCOURSE_RENEW_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  ...DISCOURSE_START_ERROR_KEYS,
  [HttpStatus.NOT_FOUND]: MAILBOX_GONE_KEY,
  [HttpStatus.CONFLICT]: 'discourse-add.error.not-discourse-account',
};

export const DISCOURSE_REASON_KEYS: Readonly<Record<string, string>> = {
  notDiscourse: 'discourse-add.error.not-discourse',
  noDeviceCode: 'discourse-add.error.no-device-code',
  readScopeNotAllowed: 'discourse-add.error.read-scope-not-allowed',
};

const DENIED_KEY = 'discourse-add.state.denied';
const WRONG_ACCOUNT_KEY = 'discourse-add.state.wrong-account';

export const DISCOURSE_STATE_KEYS: Readonly<Record<string, string>> = {
  denied: DENIED_KEY,
  expired: DISCOURSE_EXPIRED_KEY,
  alreadyExists: 'discourse-add.state.already-exists',
  wrongAccount: WRONG_ACCOUNT_KEY,
  scopeNotAllowed: 'discourse-add.state.scope-not-allowed',
  failed: DISCOURSE_FAILED_KEY,
};

export const DISCOURSE_RESTARTABLE_KEYS: readonly string[] = [DENIED_KEY, DISCOURSE_EXPIRED_KEY, WRONG_ACCOUNT_KEY, DISCOURSE_FAILED_KEY];
