// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpStatus } from '../../domain/constants/http-status.constants';

export const CREATE_HACKER_NEWS_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.BAD_REQUEST]: 'hacker-news-add.error.invalid',
  [HttpStatus.PAYLOAD_TOO_LARGE]: 'hacker-news-add.error.invalid',
  [HttpStatus.UNPROCESSABLE_ENTITY]: 'hacker-news-add.error.duplicate',
  [HttpStatus.FAILED_DEPENDENCY]: 'hacker-news-add.error.unknown-user',
  [HttpStatus.BAD_GATEWAY]: 'hacker-news-add.error.unreachable',
};
