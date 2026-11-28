// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The local calendar day of the browser as a yyyy-MM-dd key, one rule for every page that compares days (deadlines, the
 * notes per day of the dashboard), and the keys of the last days up to today. Days are stepped as calendar days, never as
 * 24 hours, so a change to or from summer time neither skips nor repeats a day.
 * @param ms - A time in milliseconds since 1970
 * @param nowMs - The current time in milliseconds since 1970
 * @param days - How many days, today included
 */
const MONTH_OFFSET = 1;
const TWO_DIGITS = 2;
const PAD = '0';

const pad = (value: number): string => String(value).padStart(TWO_DIGITS, PAD);

const keyOf = (date: Date): string => `${date.getFullYear()}-${pad(date.getMonth() + MONTH_OFFSET)}-${pad(date.getDate())}`;

export function localDayKey(ms: number): string {
  return keyOf(new Date(ms));
}

export function lastLocalDayKeys(nowMs: number, days: number): string[] {
  const now = new Date(nowMs);
  return Array.from({ length: Math.max(0, days) }, (_, index) =>
    keyOf(new Date(now.getFullYear(), now.getMonth(), now.getDate() - (days - 1 - index))),
  );
}
