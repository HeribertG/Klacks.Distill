// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { seenMarkOf, toSeenUntilTimestamp } from './seen-mark.helper';

const NOW = Date.UTC(2026, 10, 28, 12, 0);
const DAY_MS = 24 * 60 * 60 * 1000;

describe('seen mark', () => {
  it('writes the mark as an ISO timestamp in UTC', () => {
    expect(toSeenUntilTimestamp(NOW)).toBe('2026-11-28T12:00:00.000Z');
  });

  it('reads a remembered mark', () => {
    expect(seenMarkOf('2026-11-27T08:15:00.000Z', NOW)).toEqual({ sinceMs: Date.UTC(2026, 10, 27, 8, 15), remembered: true });
  });

  it('reads back what it wrote', () => {
    expect(seenMarkOf(toSeenUntilTimestamp(NOW), NOW + 1)).toEqual({ sinceMs: NOW, remembered: true });
  });

  it('counts a mark in the future as now', () => {
    expect(seenMarkOf('2026-11-29T08:00:00.000Z', NOW)).toEqual({ sinceMs: NOW, remembered: true });
  });

  it.each([null, '', 'yesterday', '2026-11-27', '{"note":"x"}', '2026-13-45T99:99:99Z'])(
    'falls back to the last 24 hours without a readable mark (%j)',
    (stored) => {
      expect(seenMarkOf(stored, NOW)).toEqual({ sinceMs: NOW - DAY_MS, remembered: false });
    },
  );
});
