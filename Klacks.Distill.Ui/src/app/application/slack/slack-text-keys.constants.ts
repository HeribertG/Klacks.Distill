// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpStatus } from '../../domain/constants/http-status.constants';
import { MAILBOX_GONE_KEY } from '../mailboxes/mailbox-text-keys.constants';

export const MISSING_SCOPES_KEY = 'slack-token.error.missing-scopes';
export const MISSING_SCOPES_UNNAMED_KEY = 'slack-token.error.missing-scopes-unnamed';
export const RATE_LIMITED_KEY = 'slack-token.error.rate-limited';
export const RATE_LIMITED_WAIT_KEY = 'slack-token.error.rate-limited-wait';

const SLACK_TOKEN_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.BAD_REQUEST]: 'slack-token.error.not-user-token',
  [HttpStatus.PAYLOAD_TOO_LARGE]: 'slack-token.error.too-long',
  [HttpStatus.FAILED_DEPENDENCY]: 'slack-token.error.refused',
  [HttpStatus.BAD_GATEWAY]: 'slack-token.error.unreachable',
};

export const CREATE_SLACK_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  ...SLACK_TOKEN_ERROR_KEYS,
  [HttpStatus.UNPROCESSABLE_ENTITY]: 'slack-add.error.duplicate',
};

export const RENEW_SLACK_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  ...SLACK_TOKEN_ERROR_KEYS,
  [HttpStatus.NOT_FOUND]: MAILBOX_GONE_KEY,
  [HttpStatus.CONFLICT]: 'slack-token.error.not-slack',
  [HttpStatus.UNPROCESSABLE_ENTITY]: 'slack-token.error.other-identity',
};

export const PROCESSING_MODE_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.BAD_REQUEST]: 'processing-mode.error.invalid',
  [HttpStatus.NOT_FOUND]: MAILBOX_GONE_KEY,
  [HttpStatus.CONFLICT]: 'processing-mode.error.not-allowed',
};
