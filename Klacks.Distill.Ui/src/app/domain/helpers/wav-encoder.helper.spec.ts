// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { WAV_TAGS, WavFormat } from '../constants/wav-format.constants';
import { encodeWav } from './wav-encoder.helper';

const SAMPLE_RATE = 16000;

const tag = (view: DataView, offset: number): string =>
  String.fromCharCode(view.getUint8(offset), view.getUint8(offset + 1), view.getUint8(offset + 2), view.getUint8(offset + 3));

describe('encodeWav', () => {
  it('writes the 44-byte header of a mono 16-bit PCM file and the samples behind it', () => {
    const bytes = encodeWav(new Float32Array([0, 0.5, -0.5]), SAMPLE_RATE);
    const view = new DataView(bytes.buffer);

    expect(bytes.byteLength).toBe(WavFormat.HEADER_BYTES + 3 * WavFormat.BYTES_PER_SAMPLE);
    expect(tag(view, 0)).toBe(WAV_TAGS.RIFF);
    expect(view.getUint32(WavFormat.OFFSET_RIFF_SIZE, true)).toBe(bytes.byteLength - 8);
    expect(tag(view, WavFormat.OFFSET_WAVE)).toBe(WAV_TAGS.WAVE);
    expect(tag(view, WavFormat.OFFSET_FMT)).toBe(WAV_TAGS.FMT);
    expect(view.getUint32(WavFormat.OFFSET_FMT_SIZE, true)).toBe(16);
    expect(view.getUint16(WavFormat.OFFSET_FORMAT, true)).toBe(1);
    expect(view.getUint16(WavFormat.OFFSET_CHANNELS, true)).toBe(1);
    expect(view.getUint32(WavFormat.OFFSET_SAMPLE_RATE, true)).toBe(SAMPLE_RATE);
    expect(view.getUint32(WavFormat.OFFSET_BYTE_RATE, true)).toBe(SAMPLE_RATE * 2);
    expect(view.getUint16(WavFormat.OFFSET_BLOCK_ALIGN, true)).toBe(2);
    expect(view.getUint16(WavFormat.OFFSET_BITS, true)).toBe(16);
    expect(tag(view, WavFormat.OFFSET_DATA)).toBe(WAV_TAGS.DATA);
    expect(view.getUint32(WavFormat.OFFSET_DATA_SIZE, true)).toBe(6);
  });

  it('converts the samples to little-endian 16-bit values and clamps what is out of range', () => {
    const view = new DataView(encodeWav(new Float32Array([0, 1, -1, 2, -2, 0.5]), SAMPLE_RATE).buffer);
    const sample = (index: number): number => view.getInt16(WavFormat.HEADER_BYTES + index * 2, true);

    expect([0, 1, 2, 3, 4, 5].map(sample)).toEqual([0, 32767, -32768, 32767, -32768, 16384]);
  });

  it('turns a value that is not a number into silence', () => {
    const view = new DataView(encodeWav(new Float32Array([Number.NaN]), SAMPLE_RATE).buffer);

    expect(view.getInt16(WavFormat.HEADER_BYTES, true)).toBe(0);
  });

  it('writes a valid file of only a header for an empty recording', () => {
    const bytes = encodeWav(new Float32Array(0), SAMPLE_RATE);

    expect(bytes.byteLength).toBe(WavFormat.HEADER_BYTES);
    expect(new DataView(bytes.buffer).getUint32(WavFormat.OFFSET_DATA_SIZE, true)).toBe(0);
  });
});
