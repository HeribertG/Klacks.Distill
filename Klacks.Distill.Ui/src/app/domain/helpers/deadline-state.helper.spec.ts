// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { deadlineState } from './deadline-state.helper';

const localTime = (year: number, monthIndex: number, day: number, hour: number, minute = 0): number =>
  new Date(year, monthIndex, day, hour, minute).getTime();

describe('deadlineState', () => {
  it('calls a deadline before the local calendar day overdue', () => {
    expect(deadlineState('2026-11-26', localTime(2026, 10, 27, 0, 5))).toBe('overdue');
    expect(deadlineState('2025-12-31', localTime(2026, 0, 1, 12))).toBe('overdue');
  });

  it('calls the deadline of the local calendar day today, from early morning to late evening', () => {
    expect(deadlineState('2026-11-27', localTime(2026, 10, 27, 0, 1))).toBe('today');
    expect(deadlineState('2026-11-27', localTime(2026, 10, 27, 23, 59))).toBe('today');
  });

  it('calls a later deadline later', () => {
    expect(deadlineState('2026-11-28', localTime(2026, 10, 27, 23, 59))).toBe('later');
    expect(deadlineState('2027-01-02', localTime(2026, 11, 31, 8))).toBe('later');
  });

  it('reads only the calendar date of a value with a time part', () => {
    expect(deadlineState('2026-11-27T00:00:00', localTime(2026, 10, 27, 22))).toBe('today');
  });
});
