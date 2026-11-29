// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { concatSamples, resampleLinear } from './audio-samples.helper';

describe('concatSamples', () => {
  it('joins the blocks in order', () => {
    expect(Array.from(concatSamples([new Float32Array([1, 2]), new Float32Array([3]), new Float32Array([4, 5])]))).toEqual([1, 2, 3, 4, 5]);
  });

  it('gives an empty array for no blocks', () => {
    expect(concatSamples([]).length).toBe(0);
  });
});

describe('resampleLinear', () => {
  it('returns the input when the rates are equal', () => {
    const samples = new Float32Array([0.1, 0.2]);

    expect(resampleLinear(samples, 16000, 16000)).toBe(samples);
  });

  it('averages the samples that fall into one new sample when downsampling by 3', () => {
    const result = resampleLinear(new Float32Array([0.3, 0.6, 0.9, -0.3, -0.6, -0.9]), 48000, 16000);

    expect(result.length).toBe(2);
    expect(result[0]).toBeCloseTo(0.6, 5);
    expect(result[1]).toBeCloseTo(-0.6, 5);
  });

  it('keeps the length in proportion for a rate that is not a whole multiple (44.1 kHz to 16 kHz)', () => {
    const result = resampleLinear(new Float32Array(44100).fill(0.25), 44100, 16000);

    expect(result.length).toBe(16000);
    expect(result[0]).toBeCloseTo(0.25, 5);
    expect(result[result.length - 1]).toBeCloseTo(0.25, 5);
  });

  it('interpolates between neighbours when upsampling', () => {
    const result = resampleLinear(new Float32Array([0, 1]), 8000, 16000);

    expect(Array.from(result)).toEqual([0, 0.5, 1, 1]);
  });

  it('gives nothing for an empty input or a rate that is not positive', () => {
    expect(resampleLinear(new Float32Array(0), 48000, 16000).length).toBe(0);
    expect(resampleLinear(new Float32Array([1]), 0, 16000).length).toBe(0);
    expect(resampleLinear(new Float32Array([1]), 48000, -1).length).toBe(0);
  });
});
