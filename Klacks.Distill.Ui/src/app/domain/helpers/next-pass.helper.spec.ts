// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { PipelineStatus } from '../models/pipeline/pipeline-status.interface';
import { nextPassMs } from './next-pass.helper';

const status = (change: Partial<PipelineStatus> = {}): PipelineStatus => ({
  running: false,
  runningSinceUtc: null,
  lastPass: { startedUtc: '2026-11-28T09:58:00Z', finishedUtc: '2026-11-28T10:00:00Z', outcome: 'Completed', counters: null },
  pollingEnabled: true,
  pollIntervalMinutes: 15,
  ...change,
});

describe('nextPassMs', () => {
  it('is the end of the last pass plus the poll interval', () => {
    expect(nextPassMs(status())).toBe(Date.UTC(2026, 10, 28, 10, 15));
  });

  it('is unknown when the automatic pass is off, no pass finished since the start, or the end time is unreadable', () => {
    expect(nextPassMs(status({ pollingEnabled: false }))).toBeNull();
    expect(nextPassMs(status({ lastPass: null }))).toBeNull();
    expect(
      nextPassMs(status({ lastPass: { startedUtc: '', finishedUtc: 'x', outcome: 'Completed', counters: null } })),
    ).toBeNull();
  });
});
