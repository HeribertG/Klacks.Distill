// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads and checks the pause of the briefing as typed: an empty field is null (never 0), and only a whole number of hours in the
 * allowed range is valid.
 * @param raw - The text of the field
 * @returns The read number, or null
 */
import { BriefingLimits } from '../constants/briefing.constants';

export function parseBriefingPause(raw: string): number | null {
  if (raw.trim() === '') return null;
  const value = Number(raw);
  return Number.isFinite(value) ? value : null;
}

export function isValidBriefingPause(value: number | null): value is number {
  return value !== null && Number.isInteger(value) && value >= BriefingLimits.PAUSE_MIN_HOURS && value <= BriefingLimits.PAUSE_MAX_HOURS;
}
