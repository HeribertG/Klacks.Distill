// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The instant before which a note must have been received for "received more than N days ago": now minus N whole days of
 * 24 hours, as a UTC ISO 8601 text ending in Z (Date.toISOString, never an offset), or null when no age is chosen.
 * @param olderThanDays - The chosen age in days, or null
 * @param nowMs - The current time in milliseconds since 1970 (UTC)
 */
import { MILLISECONDS_PER_DAY } from '../constants/time.constants';

export function receivedBeforeUtc(olderThanDays: number | null, nowMs: number): string | null {
  return olderThanDays === null ? null : new Date(nowMs - olderThanDays * MILLISECONDS_PER_DAY).toISOString();
}
