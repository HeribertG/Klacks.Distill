// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { lastLocalDayKeys, localDayKey } from './local-day.helper';

const BERLIN = 'Europe/Berlin';
const LOS_ANGELES = 'America/Los_Angeles';

const inZone = (zone: string, check: () => void): void => {
  const previous = process.env['TZ'];
  process.env['TZ'] = zone;
  try {
    check();
  } finally {
    if (previous === undefined) delete process.env['TZ'];
    else process.env['TZ'] = previous;
  }
};

describe('localDayKey', () => {
  it('names the local calendar day, from early morning to late evening', () => {
    expect(localDayKey(new Date(2026, 10, 27, 0, 1).getTime())).toBe('2026-11-27');
    expect(localDayKey(new Date(2026, 10, 27, 23, 59).getTime())).toBe('2026-11-27');
    expect(localDayKey(new Date(2026, 0, 5, 12).getTime())).toBe('2026-01-05');
  });

  it('follows the time zone of the browser, not UTC', () => {
    inZone(LOS_ANGELES, () => {
      expect(localDayKey(Date.parse('2026-11-28T03:00:00Z'))).toBe('2026-11-27');
    });
  });
});

describe('lastLocalDayKeys', () => {
  it('lists the days up to today, the oldest first', () => {
    expect(lastLocalDayKeys(new Date(2026, 10, 2, 9).getTime(), 4)).toEqual(['2026-10-30', '2026-10-31', '2026-11-01', '2026-11-02']);
  });

  it('neither skips nor repeats a day across the end of summer time', () => {
    inZone(BERLIN, () => {
      const keys = lastLocalDayKeys(new Date(2026, 9, 26, 0, 30).getTime(), 3);
      expect(keys).toEqual(['2026-10-24', '2026-10-25', '2026-10-26']);
    });
  });

  it('gives no day for a count of 0', () => {
    expect(lastLocalDayKeys(Date.now(), 0)).toEqual([]);
  });
});
