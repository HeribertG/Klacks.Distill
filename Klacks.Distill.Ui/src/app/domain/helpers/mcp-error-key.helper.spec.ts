// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { McpErrorKeys } from '../constants/mcp-error-keys.constants';
import { mcpErrorKey, mcpRefusalResultOf } from './mcp-error-key.helper';

describe('mcpRefusalResultOf', () => {
  it('reads the result name of the refusal body of the API', () => {
    expect(mcpRefusalResultOf({ result: 'TooManyTokens' })).toBe('TooManyTokens');
  });

  it.each([[null], [undefined], ['TooManyTokens'], [409], [[]], [{}], [{ result: '' }], [{ result: 3 }], [{ title: 'Bad Request' }]])(
    'gives null for %j, which is no refusal body',
    (body) => {
      expect(mcpRefusalResultOf(body)).toBeNull();
    },
  );
});

describe('mcpErrorKey', () => {
  it('gives no text for a 401: the session interceptor opens the sign-in page', () => {
    expect(mcpErrorKey(401, { result: 'TooManyTokens' })).toBeNull();
  });

  it.each([
    [409, { result: 'TooManyTokens' }, McpErrorKeys.TOO_MANY_KEYS],
    [409, { result: 'DisabledByConfiguration' }, McpErrorKeys.DISABLED_BY_CONFIGURATION],
    [409, { result: 'NotAvailableInInternetMode' }, McpErrorKeys.INTERNET_MODE],
    [400, { result: 'LabelInvalid' }, McpErrorKeys.LABEL_INVALID],
    [400, { errors: { Label: ['x'] } }, McpErrorKeys.INVALID],
    [400, null, McpErrorKeys.INVALID],
    [404, null, McpErrorKeys.NOT_FOUND],
  ])('maps %i with %j to %s', (status, body, key) => {
    expect(mcpErrorKey(status, body)).toBe(key);
  });

  it('does not take a refusal name for another status (a 409 never says LabelInvalid)', () => {
    expect(mcpErrorKey(409, { result: 'LabelInvalid' })).toBe('errors.generic');
  });

  it('gives the unreachable text for status 0 and the generic text for anything else', () => {
    expect(mcpErrorKey(0, null)).toBe('errors.unreachable');
    expect(mcpErrorKey(500, null)).toBe('errors.generic');
    expect(mcpErrorKey(413, null)).toBe('errors.generic');
  });
});

describe('mcpErrorKey with a hostile body', () => {
  it('does not take an inherited property for a refusal name', () => {
    expect(mcpErrorKey(409, { result: 'constructor' })).toBe('errors.generic');
    expect(mcpErrorKey(400, { result: '__proto__' })).toBe(McpErrorKeys.INVALID);
  });
});
