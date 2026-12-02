// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpErrorResponse, HttpHeaders } from '@angular/common/http';
import { discourseRefusal } from './discourse-refusal.helper';
import { DISCOURSE_RENEW_ERROR_KEYS, DISCOURSE_START_ERROR_KEYS } from './discourse-text-keys.constants';

const failure = (status: number, body: unknown = null, retryAfter: string | null = null): HttpErrorResponse =>
  new HttpErrorResponse({
    status,
    error: body,
    headers: retryAfter === null ? new HttpHeaders() : new HttpHeaders({ 'Retry-After': retryAfter }),
  });

describe('discourseRefusal', () => {
  it.each([
    [400, 'discourse-add.error.invalid'],
    [413, 'discourse-add.error.invalid'],
    [409, 'discourse-add.error.too-many'],
    [502, 'discourse-add.error.unreachable'],
    [500, 'errors.generic'],
    [403, 'errors.generic'],
    [0, 'errors.unreachable'],
  ])('gives a refused start with the status %s the sentence %s', (status, key) => {
    expect(discourseRefusal(failure(status), DISCOURSE_START_ERROR_KEYS)).toEqual({ key, retryAfterSeconds: null });
  });

  it.each([
    ['notDiscourse', 'discourse-add.error.not-discourse'],
    ['noDeviceCode', 'discourse-add.error.no-device-code'],
    ['readScopeNotAllowed', 'discourse-add.error.read-scope-not-allowed'],
  ])('names the reason %s of a 424', (reason, key) => {
    expect(discourseRefusal(failure(424, { reason }), DISCOURSE_START_ERROR_KEYS)).toEqual({ key, retryAfterSeconds: null });
  });

  it.each([null, {}, { reason: 'somethingNew' }, { reason: 7 }, { reason: 'constructor' }, 'text', ['notDiscourse']])(
    'gives a 424 without a known reason (%j) the general text',
    (body) => {
      expect(discourseRefusal(failure(424, body), DISCOURSE_START_ERROR_KEYS)).toEqual({ key: 'errors.generic', retryAfterSeconds: null });
    },
  );

  it('keeps the wait of a 429 when the API named one in whole seconds', () => {
    expect(discourseRefusal(failure(429, null, '30'), DISCOURSE_START_ERROR_KEYS)).toEqual({
      key: 'discourse-add.error.rate-limited-wait',
      retryAfterSeconds: 30,
    });
  });

  it.each([null, '0', '-5', 'soon', '7200', 'Wed, 21 Oct 2026 07:28:00 GMT'])('says only "later" for a 429 with the Retry-After %j', (header) => {
    expect(discourseRefusal(failure(429, null, header), DISCOURSE_START_ERROR_KEYS)).toEqual({
      key: 'discourse-add.error.rate-limited',
      retryAfterSeconds: null,
    });
  });

  it('knows the 404 and the 409 of a renewal', () => {
    expect(discourseRefusal(failure(404), DISCOURSE_RENEW_ERROR_KEYS).key).toBe('mailboxes.error.gone');
    expect(discourseRefusal(failure(409), DISCOURSE_RENEW_ERROR_KEYS).key).toBe('discourse-add.error.not-discourse-account');
  });

  it('treats an error that is not an HTTP error as an unreachable API', () => {
    expect(discourseRefusal(new Error('x'), DISCOURSE_START_ERROR_KEYS)).toEqual({ key: 'errors.unreachable', retryAfterSeconds: null });
  });
});
