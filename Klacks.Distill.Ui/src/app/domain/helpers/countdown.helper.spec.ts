// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { countdownText } from './countdown.helper';

describe('countdownText', () => {
  it.each([
    [180, '3:00'],
    [125, '2:05'],
    [9, '0:09'],
    [0, '0:00'],
    [-3, '0:00'],
    [59.7, '0:59'],
  ])('writes %s seconds as %s', (seconds, text) => {
    expect(countdownText(seconds)).toBe(text);
  });
});
