// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { formatCalendarDate, formatDayMonth, formatShortTimestamp, formatTime, formatTimestamp } from './date-format.helper';

const LOS_ANGELES = 'America/Los_Angeles';
const AUCKLAND = 'Pacific/Auckland';
const TOKYO = 'Asia/Tokyo';

describe('formatCalendarDate', () => {
  it('shows a calendar date as the same day in German and English', () => {
    expect(formatCalendarDate('2026-12-01', 'de')).toBe('01.12.2026');
    expect(formatCalendarDate('2026-12-01', 'en')).toBe('Dec 1, 2026');
    expect(formatCalendarDate('2026-01-31', 'en')).toBe('Jan 31, 2026');
  });

  it.each([LOS_ANGELES, AUCKLAND, TOKYO, 'UTC'])('keeps the day when the browser time zone is %s', (zone) => {
    const previous = process.env['TZ'];
    process.env['TZ'] = zone;
    try {
      expect(new Intl.DateTimeFormat().resolvedOptions().timeZone).toBe(zone);

      expect(formatCalendarDate('2026-12-01', 'en')).toBe('Dec 1, 2026');
      expect(formatCalendarDate('2026-12-31', 'en')).toBe('Dec 31, 2026');
    } finally {
      if (previous === undefined) delete process.env['TZ'];
      else process.env['TZ'] = previous;
    }
  });

  it('is the day the API sent, not what a naive Date would show in a time zone west of UTC', () => {
    const naive = new Intl.DateTimeFormat('en', { dateStyle: 'medium', timeZone: LOS_ANGELES }).format(new Date('2026-12-01'));

    expect(naive).toBe('Nov 30, 2026');
    expect(formatCalendarDate('2026-12-01', 'en')).toBe('Dec 1, 2026');
  });

  it.each([null, '', '01.12.2026', '2026-12-01T10:00:00Z', '2026-1-1', 'garbage'])('returns an empty text for %j', (value) => {
    expect(formatCalendarDate(value, 'de')).toBe('');
  });

  it('returns an empty text for a well-formed but impossible date', () => {
    expect(formatCalendarDate('2026-13-45', 'de')).toBe('');
  });
});

describe('formatTimestamp', () => {
  it('shows a UTC time in the given time zone, one west and one east of UTC', () => {
    expect(formatTimestamp('2026-11-26T23:30:00Z', 'en', LOS_ANGELES)).toContain('Nov 26, 2026');
    expect(formatTimestamp('2026-11-26T23:30:00Z', 'en', LOS_ANGELES)).toMatch(/3:30\sPM/);
    expect(formatTimestamp('2026-11-26T23:30:00Z', 'en', AUCKLAND)).toContain('Nov 27, 2026');
    expect(formatTimestamp('2026-11-26T23:30:00Z', 'en', AUCKLAND)).toMatch(/12:30\sPM/);
  });

  it('uses the language of the page', () => {
    expect(formatTimestamp('2026-11-26T08:30:00Z', 'de', 'UTC')).toBe('26.11.2026, 08:30');
  });

  it('treats a time without offset as UTC, never as local time', () => {
    expect(formatTimestamp('2026-11-26T23:30:00', 'en', AUCKLAND)).toBe(formatTimestamp('2026-11-26T23:30:00Z', 'en', AUCKLAND));
    expect(formatTimestamp('2026-11-26T23:30:00.123456', 'en', AUCKLAND)).toBe(formatTimestamp('2026-11-26T23:30:00Z', 'en', AUCKLAND));
  });

  it('uses the browser time zone when none is given', () => {
    expect(formatTimestamp('2026-11-26T08:30:00Z', 'en')).toContain('2026');
  });

  it.each([null, '', 'garbage'])('returns an empty text for %j', (value) => {
    expect(formatTimestamp(value, 'en')).toBe('');
  });
});

describe('formatTime', () => {
  it('shows only the time of day in the given time zone', () => {
    expect(formatTime('2026-11-26T23:30:00Z', 'de', AUCKLAND)).toBe('12:30');
    expect(formatTime('2026-11-26T23:30:00Z', 'de', LOS_ANGELES)).toBe('15:30');
  });

  it.each([null, '', 'garbage'])('returns an empty text for %j', (value) => {
    expect(formatTime(value, 'de')).toBe('');
  });
});

describe('formatShortTimestamp', () => {
  const now = Date.UTC(2026, 10, 28, 12, 0);

  it('shows day, month and time without the year in the current year', () => {
    expect(formatShortTimestamp('2026-11-26T08:30:00Z', 'de', now, 'UTC')).toBe('26.11., 08:30');
    expect(formatShortTimestamp('2026-11-26T08:30:00Z', 'en', now, 'UTC')).toBe('11/26, 08:30 AM');
  });

  it('names the year of an earlier year', () => {
    expect(formatShortTimestamp('2025-12-31T08:30:00Z', 'de', now, 'UTC')).toBe('31.12.2025, 08:30');
  });

  it('decides the year in the shown time zone', () => {
    expect(formatShortTimestamp('2025-12-31T23:30:00Z', 'de', now, AUCKLAND)).toBe('01.01., 12:30');
  });

  it('gives an empty text for a missing or broken timestamp', () => {
    expect(formatShortTimestamp(null, 'de', now)).toBe('');
    expect(formatShortTimestamp('kaputt', 'de', now)).toBe('');
  });
});

describe('formatDayMonth', () => {
  it('shows day and month of a calendar day key in the language, never shifted by the time zone', () => {
    const previous = process.env['TZ'];
    process.env['TZ'] = LOS_ANGELES;
    try {
      expect(formatDayMonth('2026-11-27', 'de')).toBe('27.11.');
      expect(formatDayMonth('2026-11-27', 'en')).toBe('11/27');
    } finally {
      if (previous === undefined) delete process.env['TZ'];
      else process.env['TZ'] = previous;
    }
  });

  it('gives an empty text for a value that is not a day key', () => {
    expect(formatDayMonth('27.11.2026', 'de')).toBe('');
  });
});
