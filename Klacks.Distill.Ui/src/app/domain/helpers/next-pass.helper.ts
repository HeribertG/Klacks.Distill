// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * When the next automatic pass is about due: the end of the last pass plus the poll interval. Null when the automatic pass
 * is off, no pass has finished since the start, or the end time cannot be read.
 * @param status - The pipeline status as the API reports it
 */
import { MILLISECONDS_PER_SECOND, SECONDS_PER_MINUTE } from '../constants/time.constants';
import { PipelineStatus } from '../models/pipeline/pipeline-status.interface';
import { parseTimestamp } from './date-format.helper';

export function nextPassMs(status: PipelineStatus): number | null {
  if (!status.pollingEnabled || status.lastPass === null) return null;
  const finished = parseTimestamp(status.lastPass.finishedUtc);
  return finished === null ? null : finished.getTime() + status.pollIntervalMinutes * SECONDS_PER_MINUTE * MILLISECONDS_PER_SECOND;
}
