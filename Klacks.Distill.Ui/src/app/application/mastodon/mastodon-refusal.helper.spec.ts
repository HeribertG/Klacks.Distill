// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpErrorResponse, HttpHeaders } from '@angular/common/http';
import { mastodonRefusal } from './mastodon-refusal.helper';
import { CREATE_MASTODON_ERROR_KEYS, RENEW_MASTODON_ERROR_KEYS } from './mastodon-text-keys.constants';

const refused = (status: number, body: unknown = null, headers: Record<string, string> = {}): HttpErrorResponse =>
  new HttpErrorResponse({ status, error: body, headers: new HttpHeaders(headers), url: '/api/mastodon-accounts' });

const KEYS: Readonly<Partial<Record<number, string>>> = { 400: 'test.bad', 422: 'test.duplicate' };
const NONE = { missingScopes: [], writableScopes: [], retryAfterSeconds: null };

describe('mastodonRefusal', () => {
  it('names the missing rights of a 412', () => {
    expect(mastodonRefusal(refused(412, { missingScopes: ['profile', 'read:notifications'], writableScopes: [] }), KEYS)).toEqual({
      key: 'mastodon-token.error.scopes-missing',
      missingScopes: ['profile', 'read:notifications'],
      writableScopes: [],
      retryAfterSeconds: null,
    });
  });

  it('names the writable rights of a 412', () => {
    expect(mastodonRefusal(refused(412, { missingScopes: [], writableScopes: ['write:statuses', 'follow'] }), KEYS)).toEqual({
      key: 'mastodon-token.error.scopes-writable',
      missingScopes: [],
      writableScopes: ['write:statuses', 'follow'],
      retryAfterSeconds: null,
    });
  });

  it('names both lists when both have names', () => {
    expect(mastodonRefusal(refused(412, { missingScopes: ['profile'], writableScopes: ['other'] }), KEYS)).toEqual({
      key: 'mastodon-token.error.scopes-both',
      missingScopes: ['profile'],
      writableScopes: ['other'],
      retryAfterSeconds: null,
    });
  });

  it('reads the names also from a 412 in the shape of problem details', () => {
    const body = { type: 'https://tools.ietf.org/html/rfc9110#section-15.5.13', title: 'Precondition Failed', status: 412, missingScopes: ['profile'] };

    expect(mastodonRefusal(refused(412, body), KEYS).missingScopes).toEqual(['profile']);
  });

  it.each([null, 'profile', ['profile'], { other: ['profile'] }, { missingScopes: 'profile', writableScopes: 7 }, { missingScopes: ['<b>x</b>', 7] }])(
    'names nothing for a 412 body of another shape (%j)',
    (body) => {
      expect(mastodonRefusal(refused(412, body), KEYS)).toEqual({ key: 'mastodon-token.error.scopes-unnamed', ...NONE });
    },
  );

  it.each([
    [{ 'Retry-After': '90' }, 'mastodon-token.error.rate-limited-wait', 90],
    [{ 'Retry-After': '1' }, 'mastodon-token.error.rate-limited-wait', 1],
    [{ 'Retry-After': '3600' }, 'mastodon-token.error.rate-limited-wait', 3600],
    [{}, 'mastodon-token.error.rate-limited', null],
    [{ 'Retry-After': '0' }, 'mastodon-token.error.rate-limited', null],
    [{ 'Retry-After': '3601' }, 'mastodon-token.error.rate-limited', null],
    [{ 'Retry-After': 'soon' }, 'mastodon-token.error.rate-limited', null],
    [{ 'Retry-After': '99999999999999999999' }, 'mastodon-token.error.rate-limited', null],
  ])('says for a 429 with %o the sentence %s and the wait %s', (headers, key, wait) => {
    expect(mastodonRefusal(refused(429, null, headers), KEYS)).toEqual({ key, missingScopes: [], writableScopes: [], retryAfterSeconds: wait });
  });

  it.each([
    [400, 'test.bad'],
    [422, 'test.duplicate'],
    [0, 'errors.unreachable'],
    [500, 'errors.generic'],
    [403, 'errors.generic'],
  ])('gives status %i the key %s', (status, key) => {
    expect(mastodonRefusal(status === 0 ? new Error('offline') : refused(status), KEYS)).toEqual({ key, ...NONE });
  });

  it('has its own sentence per documented status of the create and the renewal', () => {
    expect(mastodonRefusal(refused(424), CREATE_MASTODON_ERROR_KEYS).key).toBe('mastodon-token.error.refused');
    expect(mastodonRefusal(refused(502), CREATE_MASTODON_ERROR_KEYS).key).toBe('mastodon-token.error.unreachable');
    expect(mastodonRefusal(refused(422), CREATE_MASTODON_ERROR_KEYS).key).toBe('mastodon-add.error.duplicate');
    expect(mastodonRefusal(refused(413), CREATE_MASTODON_ERROR_KEYS).key).toBe('mastodon-token.error.too-long');
    expect(mastodonRefusal(refused(422), RENEW_MASTODON_ERROR_KEYS).key).toBe('mastodon-token.error.other-identity');
    expect(mastodonRefusal(refused(409), RENEW_MASTODON_ERROR_KEYS).key).toBe('mastodon-token.error.not-mastodon');
    expect(mastodonRefusal(refused(404), RENEW_MASTODON_ERROR_KEYS).key).toBe('mailboxes.error.gone');
  });
});
