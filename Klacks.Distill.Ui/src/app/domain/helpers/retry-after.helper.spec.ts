// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { retryAfterSecondsOf } from './retry-after.helper';

describe('retryAfterSecondsOf', () => {
  it.each([
    ['1', 1],
    ['60', 60],
    [' 90 ', 90],
    ['3600', 3600],
  ])('reads %s as %i seconds', (raw, seconds) => {
    expect(retryAfterSecondsOf(raw)).toBe(seconds);
  });

  it.each([null, '', '   ', '0', '-5', '3601', '99999999999999999999', '1.5', '1e3', 'NaN', 'Infinity', 'soon', 'Wed, 21 Oct 2026 07:28:00 GMT', '+60', '0x10'])(
    'treats %s like no header',
    (raw) => {
      expect(retryAfterSecondsOf(raw)).toBeNull();
    },
  );
});
