// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { phoneEnding } from './phone-ending.helper';

describe('phoneEnding', () => {
  it('gives the last digits and leaves out everything else', () => {
    expect(phoneEnding('+41 79 000 00 42', 2)).toBe('42');
    expect(phoneEnding('0041-79-555-01-87', 2)).toBe('87');
  });

  it('gives nothing when the number has no more digits than asked, or nothing is asked', () => {
    expect(phoneEnding('', 2)).toBe('');
    expect(phoneEnding('+4', 2)).toBe('');
    expect(phoneEnding('42', 2)).toBe('');
    expect(phoneEnding('+41 79 000 00 42', 0)).toBe('');
  });
});
