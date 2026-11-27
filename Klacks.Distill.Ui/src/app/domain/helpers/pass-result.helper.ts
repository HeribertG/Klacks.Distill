// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Tells whether the pass that this page started has left a result. A pass that fails before it really begins is not
 * recorded, so an unchanged last pass must never be read as "everything fine": only a last pass that began at or after the
 * moment the start was sent counts as the result of this start.
 * @param markerMs - Time (ms since 1970, UTC) just before the accepted start was sent; null when this page started no pass
 * @param lastPass - The last recorded pass of the API
 */
import { PassResult } from '../models/pipeline/pass-result.type';
import { PipelineLastPass } from '../models/pipeline/pipeline-last-pass.interface';
import { parseTimestamp } from './date-format.helper';

export function passResultFor(markerMs: number | null, lastPass: PipelineLastPass | null): PassResult {
  if (markerMs === null) return 'none';
  return lastPass !== null && (parseTimestamp(lastPass.startedUtc)?.getTime() ?? Number.NaN) >= markerMs ? 'result' : 'no-result';
}
