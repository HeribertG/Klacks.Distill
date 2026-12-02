// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { isValidPollInterval, parsePollInterval } from './poll-interval.helper';

describe('poll interval helper', () => {
  it('reads a cleared field as null, never as 0', () => {
    expect(parsePollInterval('')).toBeNull();
    expect(parsePollInterval('   ')).toBeNull();
  });

  it('reads a number and keeps a fraction so it can be refused', () => {
    expect(parsePollInterval('15')).toBe(15);
    expect(parsePollInterval('1.5')).toBe(1.5);
    expect(parsePollInterval('abc')).toBeNull();
  });

  it.each([5, 15, 1440])('accepts %s minutes', (value) => {
    expect(isValidPollInterval(value)).toBe(true);
  });

  it.each([null, 0, 4, 1441, 1.5, -5, Number.NaN])('refuses %s', (value) => {
    expect(isValidPollInterval(value)).toBe(false);
  });
});
