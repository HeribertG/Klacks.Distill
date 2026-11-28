// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { clampFraction, minutesUntil, remainingPassFraction, tokenUseFraction, tokenUsePercent, usageLevelOf } from './gauge-fraction.helper';

const MINUTE = 60000;

describe('gauge fractions', () => {
  it('clamps to 0..1 and reads an invalid value as 0', () => {
    expect(clampFraction(-0.5)).toBe(0);
    expect(clampFraction(0.25)).toBe(0.25);
    expect(clampFraction(3)).toBe(1);
    expect(clampFraction(Number.NaN)).toBe(0);
  });

  it('gives the token use of the budget, clamped, and the real rounded percent', () => {
    expect(tokenUseFraction(50, 200)).toBe(0.25);
    expect(tokenUseFraction(300, 200)).toBe(1);
    expect(tokenUsePercent(300, 200)).toBe(150);
    expect(tokenUsePercent(1599, 2000)).toBe(80);
  });

  it('has no percent and an empty ring with a budget of 0', () => {
    expect(tokenUsePercent(10, 0)).toBeNull();
    expect(tokenUseFraction(10, 0)).toBe(0);
  });

  it('warns from 80 % and calls 100 % and more over', () => {
    expect(usageLevelOf(79)).toBe('normal');
    expect(usageLevelOf(80)).toBe('warning');
    expect(usageLevelOf(99)).toBe('warning');
    expect(usageLevelOf(100)).toBe('over');
  });

  it('gives the share of the interval left to the next pass and the minutes, rounded up', () => {
    expect(remainingPassFraction(4 * MINUTE, 0, 16)).toBe(0.25);
    expect(remainingPassFraction(-MINUTE, 0, 15)).toBe(0);
    expect(remainingPassFraction(MINUTE, 0, 0)).toBe(0);
    expect(minutesUntil(3 * MINUTE + 1, 0)).toBe(4);
    expect(minutesUntil(-MINUTE, 0)).toBe(0);
  });
});
