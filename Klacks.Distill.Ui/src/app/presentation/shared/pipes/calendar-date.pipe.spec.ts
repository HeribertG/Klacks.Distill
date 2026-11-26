// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { CalendarDatePipe } from './calendar-date.pipe';

describe('CalendarDatePipe', () => {
  const pipe = new CalendarDatePipe();

  it('shows a calendar date as the same day in the given language', () => {
    expect(pipe.transform('2026-12-01', 'de')).toBe('01.12.2026');
    expect(pipe.transform('2026-12-01', 'en')).toBe('Dec 1, 2026');
  });

  it('gives an empty text for null or a value that is no calendar date', () => {
    expect(pipe.transform(null, 'en')).toBe('');
    expect(pipe.transform('2026-12-01T00:00:00Z', 'en')).toBe('');
  });
});
