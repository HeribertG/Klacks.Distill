// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { litBarCount, rmsOf } from './audio-level.helper';

const BARS = 10;
const GAIN = 4;

describe('audio level', () => {
  it('measures the root mean square of a block, and 0 for an empty block', () => {
    expect(rmsOf(new Float32Array([0.5, -0.5, 0.5, -0.5]))).toBeCloseTo(0.5, 6);
    expect(rmsOf(new Float32Array(0))).toBe(0);
    expect(rmsOf(new Float32Array(8))).toBe(0);
  });

  it('lights no bar for silence and all bars for a loud block, with the level amplified', () => {
    expect(litBarCount(0, BARS, GAIN)).toBe(0);
    expect(litBarCount(0.1, BARS, GAIN)).toBe(4);
    expect(litBarCount(0.25, BARS, GAIN)).toBe(BARS);
    expect(litBarCount(1, BARS, GAIN)).toBe(BARS);
  });

  it('never goes below 0 or above the number of bars', () => {
    expect(litBarCount(-1, BARS, GAIN)).toBe(0);
    expect(litBarCount(50, BARS, GAIN)).toBe(BARS);
  });
});
