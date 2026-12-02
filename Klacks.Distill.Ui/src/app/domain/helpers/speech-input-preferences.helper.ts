// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The two speech input preferences of this browser. clampPauseMs keeps the pause that ends a recording within 500 to 3000 ms
 * in steps of 100 (anything that is not a finite number gives the default of 1000); pauseMsOf reads it from the stored text.
 * bargeInOf reads the switch for speech interruption, which is off unless "on" is stored; bargeInValue is what is stored.
 * @param value - A pause in milliseconds, as typed or moved on the slider
 * @param stored - What the browser store returned; null when nothing is stored
 * @param on - The switch is on
 */
import { BargeInSetting, SpeechPause } from '../constants/assistant-speech.constants';
import { BargeInValue } from '../models/speech/barge-in-value.type';

export function clampPauseMs(value: number): number {
  if (!Number.isFinite(value)) return SpeechPause.DEFAULT_MS;
  const stepped = Math.round(value / SpeechPause.STEP_MS) * SpeechPause.STEP_MS;
  return Math.min(SpeechPause.MAX_MS, Math.max(SpeechPause.MIN_MS, stepped));
}

export function pauseMsOf(stored: string | null): number {
  return stored === null || stored.trim() === '' ? SpeechPause.DEFAULT_MS : clampPauseMs(Number(stored));
}

export function bargeInOf(stored: string | null): boolean {
  return stored === BargeInSetting.ON;
}

export function bargeInValue(on: boolean): BargeInValue {
  return on ? BargeInSetting.ON : BargeInSetting.OFF;
}
