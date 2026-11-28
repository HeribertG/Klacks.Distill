// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Whether a deadline is past, today or later, compared as calendar dates with the local calendar day of the browser, so
 * the day never shifts with the time zone (the deadline is a date without a time; only its first ten characters count).
 * @param deadline - The deadline as YYYY-MM-DD (a time part after it is ignored)
 * @param nowMs - The current time in milliseconds since 1970
 */
import { DeadlineState } from '../models/notes/deadline-state.type';
import { localDayKey } from './local-day.helper';

const ISO_DATE_LENGTH = 10;

export function deadlineState(deadline: string, nowMs: number): DeadlineState {
  const today = localDayKey(nowMs);
  const day = deadline.slice(0, ISO_DATE_LENGTH);
  if (day < today) return 'overdue';
  return day === today ? 'today' : 'later';
}
