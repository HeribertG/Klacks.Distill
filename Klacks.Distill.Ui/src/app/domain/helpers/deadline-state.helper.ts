// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Whether a deadline is past, today or later, compared as calendar dates with the local calendar day of the browser, so
 * the day never shifts with the time zone (the deadline is a date without a time; only its first ten characters count).
 * @param deadline - The deadline as YYYY-MM-DD (a time part after it is ignored)
 * @param nowMs - The current time in milliseconds since 1970
 */
import { DeadlineState } from '../models/notes/deadline-state.type';

const ISO_DATE_LENGTH = 10;
const MONTH_OFFSET = 1;
const TWO_DIGITS = 2;
const PAD = '0';

const pad = (value: number): string => String(value).padStart(TWO_DIGITS, PAD);

export function deadlineState(deadline: string, nowMs: number): DeadlineState {
  const now = new Date(nowMs);
  const today = `${now.getFullYear()}-${pad(now.getMonth() + MONTH_OFFSET)}-${pad(now.getDate())}`;
  const day = deadline.slice(0, ISO_DATE_LENGTH);
  if (day < today) return 'overdue';
  return day === today ? 'today' : 'later';
}
