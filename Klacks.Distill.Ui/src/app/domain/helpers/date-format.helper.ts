// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Formats API times for display with the browser's Intl in the UI language. A timestamp (UTC ISO 8601) is shown in the
 * browser's time zone; a time without an offset is read as UTC, never as local time. A calendar date (yyyy-MM-dd, e.g. a
 * deadline) is formatted in UTC so the day never shifts with the time zone.
 * @param value - ISO timestamp or yyyy-MM-dd date from the API
 * @param language - UI language (de or en)
 * @param timeZone - IANA time zone to show a timestamp in; the browser's time zone when omitted
 * @param nowMs - The current time (ms since 1970); the short form names the year only when it differs from this one
 * @param date - An already parsed time, shown as the time of day (formatTimeOfDate)
 * @param dayKey - A local calendar day as yyyy-MM-dd, shown as day and month only (formatDayMonth)
 */
const CALENDAR_DATE = /^\d{4}-\d{2}-\d{2}$/;
const TIMESTAMP_WITHOUT_OFFSET = /^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}(?::\d{2}(?:\.\d+)?)?$/;
const UTC_DESIGNATOR = 'Z';
const UTC_MIDNIGHT_SUFFIX = 'T00:00:00Z';
const UTC_ZONE = 'UTC';
const YEAR_PROBE_LANGUAGE = 'en';

export function parseTimestamp(value: string | null): Date | null {
  if (!value) return null;
  const text = TIMESTAMP_WITHOUT_OFFSET.test(value) ? `${value}${UTC_DESIGNATOR}` : value;
  const date = new Date(text);
  return Number.isNaN(date.getTime()) ? null : date;
}

export function formatTimestamp(value: string | null, language: string, timeZone?: string): string {
  const date = parseTimestamp(value);
  return date ? new Intl.DateTimeFormat(language, { dateStyle: 'medium', timeStyle: 'short', timeZone }).format(date) : '';
}

export function formatShortTimestamp(value: string | null, language: string, nowMs: number, timeZone?: string): string {
  const date = parseTimestamp(value);
  if (!date) return '';
  const yearOf = (moment: Date): string => new Intl.DateTimeFormat(YEAR_PROBE_LANGUAGE, { year: 'numeric', timeZone }).format(moment);
  const sameYear = yearOf(date) === yearOf(new Date(nowMs));
  return new Intl.DateTimeFormat(language, {
    day: '2-digit',
    month: '2-digit',
    ...(sameYear ? {} : { year: 'numeric' }),
    hour: '2-digit',
    minute: '2-digit',
    timeZone,
  }).format(date);
}

export function formatTime(value: string | null, language: string, timeZone?: string): string {
  const date = parseTimestamp(value);
  return date ? formatTimeOfDate(date, language, timeZone) : '';
}

export function formatTimeOfDate(date: Date, language: string, timeZone?: string): string {
  return new Intl.DateTimeFormat(language, { timeStyle: 'short', timeZone }).format(date);
}

export function formatCalendarDate(value: string | null, language: string): string {
  if (!value || !CALENDAR_DATE.test(value)) return '';
  const date = new Date(`${value}${UTC_MIDNIGHT_SUFFIX}`);
  return Number.isNaN(date.getTime())
    ? ''
    : new Intl.DateTimeFormat(language, { dateStyle: 'medium', timeZone: UTC_ZONE }).format(date);
}

export function formatDayMonth(dayKey: string, language: string): string {
  if (!CALENDAR_DATE.test(dayKey)) return '';
  const date = new Date(`${dayKey}${UTC_MIDNIGHT_SUFFIX}`);
  return Number.isNaN(date.getTime())
    ? ''
    : new Intl.DateTimeFormat(language, { day: '2-digit', month: '2-digit', timeZone: UTC_ZONE }).format(date);
}
