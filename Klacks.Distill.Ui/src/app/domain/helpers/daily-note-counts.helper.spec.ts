// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { dashboardNote, pagedOf } from '../../testing/dashboard.testing';
import { countNotesPerDay } from './daily-note-counts.helper';

const LOS_ANGELES = 'America/Los_Angeles';
const local = (day: number, hour: number): string => new Date(2026, 10, day, hour).toISOString();
const NOW = new Date(2026, 10, 28, 12).getTime();

describe('countNotesPerDay', () => {
  it('counts the notes per local day for the last 14 days, the oldest first, today last', () => {
    const days = countNotesPerDay(
      pagedOf([
        dashboardNote('a', local(28, 9)),
        dashboardNote('b', local(28, 0)),
        dashboardNote('c', local(27, 23)),
        dashboardNote('d', local(15, 8)),
        dashboardNote('e', local(14, 8)),
      ]),
      NOW,
    );

    expect(days.length).toBe(14);
    expect(days[0]).toEqual({ dayKey: '2026-11-15', count: 1 });
    expect(days[12]).toEqual({ dayKey: '2026-11-27', count: 1 });
    expect(days[13]).toEqual({ dayKey: '2026-11-28', count: 2 });
    expect(days[5]).toEqual({ dayKey: '2026-11-20', count: 0 });
  });

  it('calls the days before the oldest listed note unknown when the API has more notes', () => {
    const days = countNotesPerDay(pagedOf([dashboardNote('a', local(28, 9)), dashboardNote('b', local(25, 9))], 140), NOW);

    expect(days.filter((day) => day.count === null).map((day) => day.dayKey)).toEqual([
      '2026-11-15',
      '2026-11-16',
      '2026-11-17',
      '2026-11-18',
      '2026-11-19',
      '2026-11-20',
      '2026-11-21',
      '2026-11-22',
      '2026-11-23',
      '2026-11-24',
    ]);
    expect(days[10]).toEqual({ dayKey: '2026-11-25', count: 1 });
    expect(days[11]).toEqual({ dayKey: '2026-11-26', count: 0 });
  });

  it('knows every day when the page holds all notes, also with none', () => {
    expect(countNotesPerDay(pagedOf([]), NOW).every((day) => day.count === 0)).toBe(true);
  });

  it('calls every day unknown when the page lists nothing but the API has notes', () => {
    expect(countNotesPerDay(pagedOf([], 5), NOW).every((day) => day.count === null)).toBe(true);
  });

  it('skips a note whose received time cannot be read', () => {
    expect(countNotesPerDay(pagedOf([dashboardNote('x', 'not a time')]), NOW)[13].count).toBe(0);
  });

  it('puts a note on the local day of the browser, not the UTC day', () => {
    const previous = process.env['TZ'];
    process.env['TZ'] = LOS_ANGELES;
    try {
      const days = countNotesPerDay(pagedOf([dashboardNote('a', '2026-11-28T03:00:00Z')]), Date.parse('2026-11-28T20:00:00Z'));
      expect(days[12]).toEqual({ dayKey: '2026-11-27', count: 1 });
      expect(days[13]).toEqual({ dayKey: '2026-11-28', count: 0 });
    } finally {
      if (previous === undefined) delete process.env['TZ'];
      else process.env['TZ'] = previous;
    }
  });
});
