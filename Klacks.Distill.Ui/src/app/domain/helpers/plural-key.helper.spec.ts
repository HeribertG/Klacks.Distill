// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { pluralKey } from './plural-key.helper';

const KEYS = { one: 'x.one', other: 'x.other' };

describe('pluralKey', () => {
  it.each([
    ['de', 1, 'x.one'],
    ['de', 0, 'x.other'],
    ['de', 2, 'x.other'],
    ['en', 1, 'x.one'],
    ['en', 0, 'x.other'],
    ['it', 1, 'x.one'],
    ['it', 3, 'x.other'],
    ['fr', 0, 'x.one'],
    ['fr', 1, 'x.one'],
    ['fr', 2, 'x.other'],
  ])('takes for %s and %i the key %s', (language, count, expected) => {
    expect(pluralKey(KEYS, count, language)).toBe(expected);
  });
});
