// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { formatCount } from './number-format.helper';

describe('formatCount', () => {
  it('groups the digits by the language', () => {
    expect(formatCount(100000000, 'en')).toBe('100,000,000');
    expect(formatCount(1234567, 'de')).toBe('1.234.567');
  });

  it('writes 0 as 0', () => {
    expect(formatCount(0, 'en')).toBe('0');
  });
});
