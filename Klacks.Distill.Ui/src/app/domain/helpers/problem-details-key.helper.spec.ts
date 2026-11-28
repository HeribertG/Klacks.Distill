// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { hasProblemDetailsKey } from './problem-details-key.helper';

describe('hasProblemDetailsKey', () => {
  it('finds a key of the errors object', () => {
    expect(hasProblemDetailsKey({ status: 400, errors: { ListedAtUtc: ['x'] } }, 'ListedAtUtc')).toBe(true);
  });

  it.each<[unknown]>([
    [null],
    ['ListedAtUtc'],
    [{ status: 400 }],
    [{ errors: null }],
    [{ errors: ['ListedAtUtc'] }],
    [{ errors: { Count: ['x'] } }],
    [{ errors: { toString: undefined } }],
    [{ ListedAtUtc: ['x'] }],
  ])('does not find it in %o', (body) => {
    expect(hasProblemDetailsKey(body, 'ListedAtUtc')).toBe(false);
  });

  it('does not take an inherited property for a key', () => {
    expect(hasProblemDetailsKey({ errors: {} }, 'toString')).toBe(false);
  });
});
