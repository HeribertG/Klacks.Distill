// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads and checks the daily token budget. A cleared number field is null (never 0: 0 is a real value and means that no
 * AI call is made at all), and the API accepts only whole numbers from 0 to 100000000.
 * @param raw - The text of the number field
 * @param value - The parsed budget; null when the field is empty or not a number
 */
import { AiSettingsLimits } from '../constants/ai-settings-limits.constants';

export function parseBudget(raw: string): number | null {
  if (raw.trim() === '') {
    return null;
  }
  const value = Number(raw);
  return Number.isFinite(value) ? value : null;
}

export function isValidBudget(value: number | null): value is number {
  return (
    value !== null &&
    Number.isInteger(value) &&
    value >= AiSettingsLimits.DAILY_BUDGET_MIN &&
    value <= AiSettingsLimits.DAILY_BUDGET_MAX
  );
}
