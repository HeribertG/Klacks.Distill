// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Shows how long a pass took in plain words of the UI language ("2 Minuten 5 Sekunden"), with the plural of the browser's
 * Intl. The parts that are zero are left out, except that no time at all reads "0 seconds".
 * @param startedUtc - UTC timestamp of the start
 * @param finishedUtc - UTC timestamp of the end
 * @param totalSeconds - Duration in whole seconds
 * @param milliseconds - Duration in milliseconds (formatMilliseconds: below one second in milliseconds, else in seconds with one decimal)
 * @param language - UI language (de or en)
 */
import { MILLISECONDS_PER_SECOND, SECONDS_PER_MINUTE } from '../constants/time.constants';
import { parseTimestamp } from './date-format.helper';

const MINUTES_PER_HOUR = 60;

export function durationSeconds(startedUtc: string, finishedUtc: string): number | null {
  const started = parseTimestamp(startedUtc);
  const finished = parseTimestamp(finishedUtc);
  const milliseconds = started && finished ? finished.getTime() - started.getTime() : Number.NaN;
  return Number.isNaN(milliseconds) || milliseconds < 0 ? null : Math.floor(milliseconds / MILLISECONDS_PER_SECOND);
}

function unitText(value: number, unit: 'hour' | 'minute' | 'second', language: string): string {
  return new Intl.NumberFormat(language, { style: 'unit', unit, unitDisplay: 'long' }).format(value);
}

export function formatMilliseconds(milliseconds: number, language: string): string {
  if (milliseconds < MILLISECONDS_PER_SECOND) {
    return new Intl.NumberFormat(language, { style: 'unit', unit: 'millisecond', unitDisplay: 'short', maximumFractionDigits: 0 }).format(
      Math.max(0, milliseconds),
    );
  }
  return new Intl.NumberFormat(language, { style: 'unit', unit: 'second', unitDisplay: 'short', maximumFractionDigits: 1 }).format(
    milliseconds / MILLISECONDS_PER_SECOND,
  );
}

export function formatDuration(totalSeconds: number, language: string): string {
  const seconds = totalSeconds % SECONDS_PER_MINUTE;
  const totalMinutes = Math.floor(totalSeconds / SECONDS_PER_MINUTE);
  const minutes = totalMinutes % MINUTES_PER_HOUR;
  const hours = Math.floor(totalMinutes / MINUTES_PER_HOUR);
  const parts = [
    hours > 0 ? unitText(hours, 'hour', language) : null,
    minutes > 0 ? unitText(minutes, 'minute', language) : null,
    seconds > 0 || totalSeconds === 0 ? unitText(seconds, 'second', language) : null,
  ];
  return parts.filter((part): part is string => part !== null).join(' ');
}
