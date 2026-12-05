// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { groupTotpKey } from './totp-key.helper';

describe('groupTotpKey', () => {
  it('splits the key into groups of four', () => {
    expect(groupTotpKey('GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ')).toBe('GEZD GNBV GY3T QOJQ GEZD GNBV GY3T QOJQ');
    expect(groupTotpKey('ABCDEF')).toBe('ABCD EF');
    expect(groupTotpKey('')).toBe('');
  });
});