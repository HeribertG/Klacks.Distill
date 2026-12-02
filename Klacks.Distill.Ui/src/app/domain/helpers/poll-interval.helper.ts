// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads and checks the poll interval. A cleared number field is null (never 0), and the API accepts only whole numbers of minutes
 * from 5 to 1440.
 * @param raw - The text of the number field
 * @param value - The parsed interval; null when the field is empty or not a number
 */
import { PollingLimits } from '../constants/polling-limits.constants';

export function parsePollInterval(raw: string): number | null {
  if (raw.trim() === '') {
    return null;
  }
  const value = Number(raw);
  return Number.isFinite(value) ? value : null;
}

export function isValidPollInterval(value: number | null): value is number {
  return (
    value !== null &&
    Number.isInteger(value) &&
    value >= PollingLimits.INTERVAL_MIN_MINUTES &&
    value <= PollingLimits.INTERVAL_MAX_MINUTES
  );
}
