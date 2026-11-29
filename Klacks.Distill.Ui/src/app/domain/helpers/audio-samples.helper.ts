// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Pure helpers for recorded audio samples. concatSamples joins the blocks of a recording into one array. resampleLinear
 * converts a mono recording to another sample rate: downsampling averages the samples that fall into one new sample (so
 * high tones do not fold back into the speech), upsampling interpolates between neighbours; the same rate returns the input.
 * @param chunks - The blocks of one recording, in order
 * @param samples - Mono samples between -1 and 1
 * @param fromRate - Sample rate of the input in Hz
 * @param toRate - Sample rate of the result in Hz
 */
export function concatSamples(chunks: readonly Float32Array[]): Float32Array<ArrayBuffer> {
  const total = chunks.reduce((sum, chunk) => sum + chunk.length, 0);
  const joined = new Float32Array(total);
  let offset = 0;
  for (const chunk of chunks) {
    joined.set(chunk, offset);
    offset += chunk.length;
  }
  return joined;
}

export function resampleLinear(samples: Float32Array<ArrayBuffer>, fromRate: number, toRate: number): Float32Array<ArrayBuffer> {
  if (fromRate <= 0 || toRate <= 0 || samples.length === 0) return new Float32Array(0);
  if (fromRate === toRate) return samples;
  const ratio = fromRate / toRate;
  const length = Math.floor(samples.length / ratio);
  const result = new Float32Array(length);
  for (let index = 0; index < length; index++) {
    result[index] = ratio > 1 ? averageAround(samples, index, ratio) : interpolateAt(samples, index * ratio);
  }
  return result;
}

function averageAround(samples: Float32Array, index: number, ratio: number): number {
  const start = Math.floor(index * ratio);
  const end = Math.min(samples.length, Math.max(start + 1, Math.floor((index + 1) * ratio)));
  let sum = 0;
  for (let position = start; position < end; position++) sum += samples[position];
  return sum / (end - start);
}

function interpolateAt(samples: Float32Array, position: number): number {
  const before = Math.floor(position);
  const after = Math.min(before + 1, samples.length - 1);
  const fraction = position - before;
  return samples[before] * (1 - fraction) + samples[after] * fraction;
}
