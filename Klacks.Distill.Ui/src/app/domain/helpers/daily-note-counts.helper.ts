// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Counts the notes per local calendar day for the last days up to today (the same local-day rule as the deadlines), from
 * the newest page of the notes. When the API has more notes than it listed, the days before the day of the oldest listed
 * note are unknown (count null): the page says nothing about them. The day of the oldest listed note itself counts what
 * the page lists.
 * @param page - The newest notes as the API listed them
 * @param nowMs - The current time in milliseconds since 1970
 * @param days - How many days, today included
 */
import { DASHBOARD_CHART_DAYS } from '../constants/dashboard.constants';
import { DayNoteCount } from '../models/dashboard/day-note-count.interface';
import { NoteListItem } from '../models/notes/note-list-item.interface';
import { PagedList } from '../models/shared/paged-list.interface';
import { parseTimestamp } from './date-format.helper';
import { lastLocalDayKeys, localDayKey } from './local-day.helper';

const dayKeyOf = (note: NoteListItem): string | null => {
  const received = parseTimestamp(note.receivedUtc);
  return received === null ? null : localDayKey(received.getTime());
};

export function countNotesPerDay(page: PagedList<NoteListItem>, nowMs: number, days = DASHBOARD_CHART_DAYS): DayNoteCount[] {
  const counts = new Map<string, number>();
  let oldestKey: string | null = null;
  for (const note of page.items) {
    const key = dayKeyOf(note);
    if (key === null) continue;
    counts.set(key, (counts.get(key) ?? 0) + 1);
    if (oldestKey === null || key < oldestKey) oldestKey = key;
  }
  const complete = page.totalCount <= page.items.length;
  return lastLocalDayKeys(nowMs, days).map((dayKey) => {
    const known = complete || (oldestKey !== null && dayKey >= oldestKey);
    return { dayKey, count: known ? (counts.get(dayKey) ?? 0) : null };
  });
}
