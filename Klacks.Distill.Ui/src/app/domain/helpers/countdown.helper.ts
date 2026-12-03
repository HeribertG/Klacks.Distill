// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A countdown in minutes and seconds ("2:05", "0:09"), for the time a code or a link is still valid.
 * @param seconds - Whole seconds left; never below zero
 */
import { SECONDS_PER_MINUTE } from '../constants/time.constants';

const SECONDS_DIGITS = 2;
const PAD = '0';

export function countdownText(seconds: number): string {
  const whole = Math.max(0, Math.floor(seconds));
  const minutes = Math.floor(whole / SECONDS_PER_MINUTE);
  return `${minutes}:${String(whole % SECONDS_PER_MINUTE).padStart(SECONDS_DIGITS, PAD)}`;
}
