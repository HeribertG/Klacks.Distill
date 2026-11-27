// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { PipelineLastPass } from '../models/pipeline/pipeline-last-pass.interface';
import { passResultFor } from './pass-result.helper';

const MARKER_MS = Date.parse('2026-11-26T10:00:00Z');

const lastPass = (startedUtc: string): PipelineLastPass => ({
  startedUtc,
  finishedUtc: '2026-11-26T10:05:00Z',
  outcome: 'Completed',
  counters: null,
});

describe('passResultFor', () => {
  it('has nothing to say when this page started no pass', () => {
    expect(passResultFor(null, lastPass('2026-11-26T10:01:00Z'))).toBe('none');
    expect(passResultFor(null, null)).toBe('none');
  });

  it('knows the result when the last pass began after the start was sent', () => {
    expect(passResultFor(MARKER_MS, lastPass('2026-11-26T10:00:01Z'))).toBe('result');
  });

  it('counts a pass that began in the same millisecond as the start as the result', () => {
    expect(passResultFor(MARKER_MS, lastPass('2026-11-26T10:00:00Z'))).toBe('result');
  });

  it('has no result when the last pass is older than the start', () => {
    expect(passResultFor(MARKER_MS, lastPass('2026-11-26T09:59:59Z'))).toBe('no-result');
  });

  it('has no result when there is no last pass at all', () => {
    expect(passResultFor(MARKER_MS, null)).toBe('no-result');
  });

  it('has no result when the time of the last pass cannot be read', () => {
    expect(passResultFor(MARKER_MS, lastPass('not a time'))).toBe('no-result');
  });

  it('reads a time without an offset as UTC, also when the browser time zone is east of UTC', () => {
    const previous = process.env['TZ'];
    process.env['TZ'] = 'Asia/Tokyo';
    try {
      expect(new Intl.DateTimeFormat().resolvedOptions().timeZone).toBe('Asia/Tokyo');

      expect(passResultFor(MARKER_MS, lastPass('2026-11-26T10:00:00.5000000'))).toBe('result');
      expect(passResultFor(MARKER_MS, lastPass('2026-11-26T09:59:59.5000000'))).toBe('no-result');
    } finally {
      if (previous === undefined) delete process.env['TZ'];
      else process.env['TZ'] = previous;
    }
  });
});
