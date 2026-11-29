// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Level of a block of audio for the level meter. rmsOf is the root mean square of the samples (0 for an empty block);
 * litBarCount turns it into the number of lit bars of the meter: the level is amplified (speech is quiet next to full scale),
 * capped at full scale and rounded to whole bars.
 * @param samples - Mono samples between -1 and 1
 * @param rms - Root mean square of a block
 * @param barCount - Number of bars of the meter
 * @param gain - Factor applied to the level before it is mapped to the bars
 */
export function rmsOf(samples: Float32Array): number {
  if (samples.length === 0) return 0;
  let sum = 0;
  for (const sample of samples) sum += sample * sample;
  return Math.sqrt(sum / samples.length);
}

export function litBarCount(rms: number, barCount: number, gain: number): number {
  const scaled = Math.min(1, Math.max(0, rms * gain));
  return Math.round(scaled * barCount);
}
