// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpStatus } from '../../domain/constants/http-status.constants';
import { MAILBOX_GONE_KEY } from '../mailboxes/mailbox-text-keys.constants';

export const SCOPES_BOTH_KEY = 'mastodon-token.error.scopes-both';
export const SCOPES_MISSING_KEY = 'mastodon-token.error.scopes-missing';
export const SCOPES_WRITABLE_KEY = 'mastodon-token.error.scopes-writable';
export const SCOPES_UNNAMED_KEY = 'mastodon-token.error.scopes-unnamed';
export const RATE_LIMITED_KEY = 'mastodon-token.error.rate-limited';
export const RATE_LIMITED_WAIT_KEY = 'mastodon-token.error.rate-limited-wait';

const MASTODON_TOKEN_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.BAD_REQUEST]: 'mastodon-token.error.invalid',
  [HttpStatus.PAYLOAD_TOO_LARGE]: 'mastodon-token.error.too-long',
  [HttpStatus.FAILED_DEPENDENCY]: 'mastodon-token.error.refused',
  [HttpStatus.BAD_GATEWAY]: 'mastodon-token.error.unreachable',
};

export const CREATE_MASTODON_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  ...MASTODON_TOKEN_ERROR_KEYS,
  [HttpStatus.UNPROCESSABLE_ENTITY]: 'mastodon-add.error.duplicate',
};

export const RENEW_MASTODON_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  ...MASTODON_TOKEN_ERROR_KEYS,
  [HttpStatus.NOT_FOUND]: MAILBOX_GONE_KEY,
  [HttpStatus.CONFLICT]: 'mastodon-token.error.not-mastodon',
  [HttpStatus.UNPROCESSABLE_ENTITY]: 'mastodon-token.error.other-identity',
};
