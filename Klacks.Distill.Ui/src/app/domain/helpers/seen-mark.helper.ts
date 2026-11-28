// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The "seen until" mark of the dashboard: the moment up to which the owner has looked at the new notes, kept in the browser
 * as an ISO timestamp only (never note content). Without a readable mark (first visit, cleared or blocked storage, private
 * window, a value that is not a time) the last 24 hours count as new. A mark in the future (a clock set back) counts as now.
 * @param nowMs - The current time in milliseconds since 1970
 * @param stored - The stored mark as read from the browser; null when there is none or the storage could not be read
 */
import { MILLISECONDS_PER_SECOND, MINUTES_PER_HOUR, SECONDS_PER_MINUTE } from '../constants/time.constants';
import { NEW_NOTES_FALLBACK_HOURS } from '../constants/dashboard.constants';
import { SeenMark } from '../models/dashboard/seen-mark.interface';
import { SeenUntilTimestamp } from '../models/preferences/seen-until-timestamp.type';
import { parseTimestamp } from './date-format.helper';

const FALLBACK_MS = NEW_NOTES_FALLBACK_HOURS * MINUTES_PER_HOUR * SECONDS_PER_MINUTE * MILLISECONDS_PER_SECOND;
const ISO_TIMESTAMP = /^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(?:\.\d+)?Z$/;

export function toSeenUntilTimestamp(nowMs: number): SeenUntilTimestamp {
  return new Date(nowMs).toISOString() as SeenUntilTimestamp;
}

export function seenMarkOf(stored: string | null, nowMs: number): SeenMark {
  const parsed = stored !== null && ISO_TIMESTAMP.test(stored) ? parseTimestamp(stored) : null;
  return parsed !== null ? { sinceMs: Math.min(parsed.getTime(), nowMs), remembered: true } : { sinceMs: nowMs - FALLBACK_MS, remembered: false };
}
