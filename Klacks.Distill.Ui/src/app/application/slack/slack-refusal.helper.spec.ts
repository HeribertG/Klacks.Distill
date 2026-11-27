// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpErrorResponse, HttpHeaders } from '@angular/common/http';
import { missingScopesOf, slackRefusal } from './slack-refusal.helper';
import { CREATE_SLACK_ERROR_KEYS, PROCESSING_MODE_ERROR_KEYS, RENEW_SLACK_ERROR_KEYS } from './slack-text-keys.constants';

const refused = (status: number, body: unknown = null, headers: Record<string, string> = {}): HttpErrorResponse =>
  new HttpErrorResponse({ status, error: body, headers: new HttpHeaders(headers), url: '/api/slack-accounts' });

const KEYS: Readonly<Partial<Record<number, string>>> = { 400: 'test.bad', 422: 'test.duplicate' };

describe('slackRefusal', () => {
  it('names the known missing permissions of a 412, in the order of the manifest', () => {
    expect(slackRefusal(refused(412, { missingScopes: ['search:read', 'im:history'] }), KEYS)).toEqual({
      key: 'slack-token.error.missing-scopes',
      missingScopes: ['im:history', 'search:read'],
      retryAfterSeconds: null,
    });
  });

  it('reads the names also from a 412 in the shape of problem details', () => {
    const body = { type: 'https://tools.ietf.org/html/rfc9110#section-15.5.13', title: 'Precondition Failed', status: 412, missingScopes: ['users:read'] };

    expect(slackRefusal(refused(412, body), KEYS)).toEqual({
      key: 'slack-token.error.missing-scopes',
      missingScopes: ['users:read'],
      retryAfterSeconds: null,
    });
  });

  it('drops every name of a 412 it does not know, and then names none', () => {
    expect(slackRefusal(refused(412, { missingScopes: ['<img src=x onerror=alert(1)>', 'chat:write'] }), KEYS)).toEqual({
      key: 'slack-token.error.missing-scopes-unnamed',
      missingScopes: [],
      retryAfterSeconds: null,
    });
  });

  it.each([null, 'im:read', '{"missingScopes":["im:read"]}', { other: ['im:read'] }, { missingScopes: 'im:read' }, ['im:read'], { missingScopes: [7, null] }])(
    'names no permission for a 412 body of another shape (%j)',
    (body) => {
      const refusal = slackRefusal(refused(412, body), KEYS);

      expect(refusal.key).toBe('slack-token.error.missing-scopes-unnamed');
      expect(refusal.missingScopes).toEqual([]);
    },
  );

  it('keeps the wait of a 429 with Retry-After in seconds', () => {
    expect(slackRefusal(refused(429, null, { 'Retry-After': '90' }), KEYS)).toEqual({
      key: 'slack-token.error.rate-limited-wait',
      missingScopes: [],
      retryAfterSeconds: 90,
    });
  });

  it.each<Record<string, string>>([{}, { 'Retry-After': '0' }, { 'Retry-After': 'soon' }, { 'Retry-After': 'Wed, 21 Oct 2026 07:28:00 GMT' }])(
    'says "later" for a 429 without a usable wait (%j)',
    (headers) => {
      expect(slackRefusal(refused(429, null, headers), KEYS)).toEqual({ key: 'slack-token.error.rate-limited', missingScopes: [], retryAfterSeconds: null });
    },
  );

  it.each([
    ['1', 1],
    ['3600', 3600],
  ])('keeps a wait of %s seconds, the range the API documents', (value, seconds) => {
    expect(slackRefusal(refused(429, null, { 'Retry-After': value }), KEYS)).toEqual({
      key: 'slack-token.error.rate-limited-wait',
      missingScopes: [],
      retryAfterSeconds: seconds,
    });
  });

  it.each([
    ['3601 seconds', '3601'],
    ['10^9 seconds', '1000000000'],
    ['a number of 400 digits', '9'.repeat(400)],
  ])('says "later" for a 429 with a wait of %s, beyond what the API sends', (_label, value) => {
    expect(slackRefusal(refused(429, null, { 'Retry-After': value }), KEYS)).toEqual({ key: 'slack-token.error.rate-limited', missingScopes: [], retryAfterSeconds: null });
  });

  it('takes the key of the call for a documented status', () => {
    expect(slackRefusal(refused(422), KEYS)).toEqual({ key: 'test.duplicate', missingScopes: [], retryAfterSeconds: null });
  });

  it('says that Distill does not answer for status 0 or an error that is not HTTP, and the generic text for any other status', () => {
    expect(slackRefusal(new HttpErrorResponse({ status: 0, error: new ProgressEvent('error') }), KEYS).key).toBe('errors.unreachable');
    expect(slackRefusal(new Error('boom'), KEYS).key).toBe('errors.unreachable');
    expect(slackRefusal(refused(500), KEYS).key).toBe('errors.generic');
    expect(slackRefusal(refused(403), KEYS).key).toBe('errors.generic');
  });
});

describe('missingScopesOf', () => {
  it('reads nothing from an error that is not HTTP', () => {
    expect(missingScopesOf({ error: { missingScopes: ['im:read'] } })).toEqual([]);
  });
});

describe('the status tables of the Slack writes', () => {
  it.each([
    [400, 'slack-token.error.invalid'],
    [413, 'slack-token.error.too-long'],
    [422, 'slack-add.error.duplicate'],
    [424, 'slack-token.error.refused'],
    [502, 'slack-token.error.unreachable'],
    [500, 'errors.generic'],
  ])('gives the create status %i the text %s', (status, key) => {
    expect(slackRefusal(refused(status), CREATE_SLACK_ERROR_KEYS).key).toBe(key);
  });

  it.each([
    [400, 'slack-token.error.invalid'],
    [404, 'mailboxes.error.gone'],
    [409, 'slack-token.error.not-slack'],
    [413, 'slack-token.error.too-long'],
    [422, 'slack-token.error.other-identity'],
    [424, 'slack-token.error.refused'],
    [502, 'slack-token.error.unreachable'],
  ])('gives the renewal status %i the text %s', (status, key) => {
    expect(slackRefusal(refused(status), RENEW_SLACK_ERROR_KEYS).key).toBe(key);
  });

  it('has its own texts for the mode change', () => {
    expect(PROCESSING_MODE_ERROR_KEYS).toEqual({ 400: 'processing-mode.error.invalid', 404: 'mailboxes.error.gone', 409: 'processing-mode.error.not-allowed' });
  });
});
