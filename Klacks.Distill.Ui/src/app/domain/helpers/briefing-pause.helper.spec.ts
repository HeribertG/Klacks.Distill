// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { isValidBriefingPause, parseBriefingPause } from './briefing-pause.helper';

describe('briefing pause', () => {
  it.each([
    ['3', 3],
    [' 24 ', 24],
    ['', null],
    ['  ', null],
    ['abc', null],
  ])('reads %j as %j', (raw, expected) => {
    expect(parseBriefingPause(raw)).toBe(expected);
  });

  it.each([
    [1, true],
    [24, true],
    [0, false],
    [25, false],
    [2.5, false],
    [null, false],
  ])('judges %j as valid: %j', (value, expected) => {
    expect(isValidBriefingPause(value)).toBe(expected);
  });
});
