// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The line beside the ring of the tile "Abruf", as an i18n key with its values, so it never contradicts the ring: while a pass
 * runs it says since when (without a time when the start is not known yet); otherwise it names the next automatic pass by its
 * time of day, the interval while no next pass is known, or that the automatic pass is off.
 * @param status - The pipeline status
 * @param nextMs - When the next automatic pass is about due (ms since 1970); null when unknown or off
 * @param language - The UI language for the time of day
 */
import { formatTime, formatTimeOfDate } from '../../domain/helpers/date-format.helper';
import { PipelineStatus } from '../../domain/models/pipeline/pipeline-status.interface';
import { RUN_LINE_KEYS } from './dashboard-ring-keys.constants';
import { RunLineView } from './run-line-view.interface';

export function runLineOf(status: PipelineStatus, nextMs: number | null, language: string): RunLineView {
  if (status.running) {
    const time = formatTime(status.runningSinceUtc, language);
    return time === '' ? { key: RUN_LINE_KEYS.runningNoTime, params: {} } : { key: RUN_LINE_KEYS.running, params: { time } };
  }
  if (!status.pollingEnabled) return { key: RUN_LINE_KEYS.off, params: {} };
  if (nextMs === null) return { key: RUN_LINE_KEYS.every, params: { minutes: status.pollIntervalMinutes } };
  return { key: RUN_LINE_KEYS.nextAt, params: { time: formatTimeOfDate(new Date(nextMs), language) } };
}
