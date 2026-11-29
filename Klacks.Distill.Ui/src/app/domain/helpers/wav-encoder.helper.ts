// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Encodes mono samples as a RIFF/WAVE file with 16-bit PCM, the only format Distill's speech route accepts (one channel,
 * format 1, 16 bits): a 44-byte header followed by the little-endian samples. Samples are clamped to the range -1 to 1;
 * a value that is not a number becomes silence.
 * @param samples - Mono samples between -1 and 1
 * @param sampleRate - Sample rate of the samples in Hz
 */
import { WAV_TAGS, WavFormat } from '../constants/wav-format.constants';

function writeTag(view: DataView, offset: number, tag: string): void {
  for (let index = 0; index < tag.length; index++) view.setUint8(offset + index, tag.charCodeAt(index));
}

function toPcm16(sample: number): number {
  if (Number.isNaN(sample)) return 0;
  const clamped = Math.min(1, Math.max(-1, sample));
  return Math.round(clamped < 0 ? clamped * WavFormat.PCM16_MIN_MAGNITUDE : clamped * WavFormat.PCM16_MAX);
}

export function encodeWav(samples: Float32Array, sampleRate: number): Uint8Array<ArrayBuffer> {
  const dataBytes = samples.length * WavFormat.BYTES_PER_SAMPLE;
  const bytes = new Uint8Array(WavFormat.HEADER_BYTES + dataBytes);
  const view = new DataView(bytes.buffer);
  const blockAlign = WavFormat.CHANNELS * WavFormat.BYTES_PER_SAMPLE;
  writeTag(view, 0, WAV_TAGS.RIFF);
  view.setUint32(WavFormat.OFFSET_RIFF_SIZE, WavFormat.RIFF_CHUNK_OVERHEAD_BYTES + dataBytes, true);
  writeTag(view, WavFormat.OFFSET_WAVE, WAV_TAGS.WAVE);
  writeTag(view, WavFormat.OFFSET_FMT, WAV_TAGS.FMT);
  view.setUint32(WavFormat.OFFSET_FMT_SIZE, WavFormat.FMT_CHUNK_BYTES, true);
  view.setUint16(WavFormat.OFFSET_FORMAT, WavFormat.PCM_FORMAT, true);
  view.setUint16(WavFormat.OFFSET_CHANNELS, WavFormat.CHANNELS, true);
  view.setUint32(WavFormat.OFFSET_SAMPLE_RATE, sampleRate, true);
  view.setUint32(WavFormat.OFFSET_BYTE_RATE, sampleRate * blockAlign, true);
  view.setUint16(WavFormat.OFFSET_BLOCK_ALIGN, blockAlign, true);
  view.setUint16(WavFormat.OFFSET_BITS, WavFormat.BITS_PER_SAMPLE, true);
  writeTag(view, WavFormat.OFFSET_DATA, WAV_TAGS.DATA);
  view.setUint32(WavFormat.OFFSET_DATA_SIZE, dataBytes, true);
  samples.forEach((sample, index) => view.setInt16(WavFormat.HEADER_BYTES + index * WavFormat.BYTES_PER_SAMPLE, toPcm16(sample), true));
  return bytes;
}
