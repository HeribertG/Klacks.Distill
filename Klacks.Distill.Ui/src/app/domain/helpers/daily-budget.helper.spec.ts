// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { isValidBudget, parseBudget } from './daily-budget.helper';

describe('parseBudget', () => {
  it('turns a cleared field into null, never into 0', () => {
    expect(parseBudget('')).toBeNull();
    expect(parseBudget('   ')).toBeNull();
  });

  it('keeps the number 0 as 0', () => {
    expect(parseBudget('0')).toBe(0);
  });

  it('reads whole and decimal numbers', () => {
    expect(parseBudget('250000')).toBe(250000);
    expect(parseBudget('1.5')).toBe(1.5);
  });

  it('turns text that is no number into null', () => {
    expect(parseBudget('abc')).toBeNull();
    expect(parseBudget('Infinity')).toBeNull();
  });
});

describe('isValidBudget', () => {
  it('refuses null (a missing budget, the API answers 400)', () => {
    expect(isValidBudget(null)).toBe(false);
  });

  it('accepts 0, the maximum and whole numbers in between', () => {
    expect(isValidBudget(0)).toBe(true);
    expect(isValidBudget(100_000_000)).toBe(true);
    expect(isValidBudget(250000)).toBe(true);
  });

  it('refuses a negative number, one above the maximum and a fraction', () => {
    expect(isValidBudget(-1)).toBe(false);
    expect(isValidBudget(100_000_001)).toBe(false);
    expect(isValidBudget(1.5)).toBe(false);
  });
});
