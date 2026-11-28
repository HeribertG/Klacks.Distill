// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The fractions of the dashboard's ring gauges, always clamped to 0..1: today's token use of the daily budget (with the
 * rounded percent, which may be above 100, and its level, both from the same rounded value) and the time left to the next
 * automatic pass as a share of the poll interval (with the whole minutes left, rounded up).
 * @param used - Tokens used today
 * @param budget - The daily token budget; 0 or less means the AI is off
 * @param nextMs - When the next pass is about due (ms since 1970)
 * @param nowMs - The current time (ms since 1970)
 * @param intervalMinutes - The poll interval in minutes
 */
import { PERCENT_SCALE, TOKEN_OVER_PERCENT, TOKEN_WARNING_PERCENT } from '../constants/dashboard.constants';
import { MILLISECONDS_PER_SECOND, SECONDS_PER_MINUTE } from '../constants/time.constants';
import { UsageLevel } from '../models/dashboard/usage-level.type';

const MS_PER_MINUTE = SECONDS_PER_MINUTE * MILLISECONDS_PER_SECOND;

export function clampFraction(value: number): number {
  if (!Number.isFinite(value) || value <= 0) return 0;
  return Math.min(value, 1);
}

export function tokenUsePercent(used: number, budget: number): number | null {
  return budget > 0 ? Math.round((used / budget) * PERCENT_SCALE) : null;
}

export function tokenUseFraction(used: number, budget: number): number {
  return budget > 0 ? clampFraction(used / budget) : 0;
}

export function usageLevelOf(percent: number): UsageLevel {
  if (percent >= TOKEN_OVER_PERCENT) return 'over';
  return percent >= TOKEN_WARNING_PERCENT ? 'warning' : 'normal';
}

export function remainingPassFraction(nextMs: number, nowMs: number, intervalMinutes: number): number {
  return intervalMinutes > 0 ? clampFraction((nextMs - nowMs) / (intervalMinutes * MS_PER_MINUTE)) : 0;
}

export function minutesUntil(nextMs: number, nowMs: number): number {
  return Math.max(0, Math.ceil((nextMs - nowMs) / MS_PER_MINUTE));
}
