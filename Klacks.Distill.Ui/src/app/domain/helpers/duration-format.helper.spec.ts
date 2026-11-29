// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { durationSeconds, formatDuration, formatMilliseconds } from './duration-format.helper';

describe('durationSeconds', () => {
  it('counts whole seconds between two UTC timestamps', () => {
    expect(durationSeconds('2026-11-26T10:00:00Z', '2026-11-26T10:02:05Z')).toBe(125);
    expect(durationSeconds('2026-11-26T10:00:00Z', '2026-11-26T10:00:00.900Z')).toBe(0);
  });

  it('reads a time without an offset as UTC', () => {
    expect(durationSeconds('2026-11-26T10:00:00', '2026-11-26T10:00:30')).toBe(30);
  });

  it('is null when a time is unreadable or the pass ended before it began', () => {
    expect(durationSeconds('x', '2026-11-26T10:00:00Z')).toBeNull();
    expect(durationSeconds('2026-11-26T10:00:00Z', '')).toBeNull();
    expect(durationSeconds('2026-11-26T10:00:05Z', '2026-11-26T10:00:00Z')).toBeNull();
  });
});

describe('formatDuration', () => {
  it('uses plain words with the right plural in German', () => {
    expect(formatDuration(1, 'de')).toBe('1 Sekunde');
    expect(formatDuration(5, 'de')).toBe('5 Sekunden');
    expect(formatDuration(60, 'de')).toBe('1 Minute');
    expect(formatDuration(125, 'de')).toBe('2 Minuten 5 Sekunden');
    expect(formatDuration(3725, 'de')).toBe('1 Stunde 2 Minuten 5 Sekunden');
  });

  it('uses plain words with the right plural in English', () => {
    expect(formatDuration(1, 'en')).toBe('1 second');
    expect(formatDuration(61, 'en')).toBe('1 minute 1 second');
    expect(formatDuration(7200, 'en')).toBe('2 hours');
  });

  it('writes zero seconds for no time at all', () => {
    expect(formatDuration(0, 'en')).toBe('0 seconds');
  });
});

describe('formatMilliseconds', () => {
  it('shows less than a second in milliseconds and the rest in seconds with at most one decimal', () => {
    expect(formatMilliseconds(250, 'en')).toMatch(/^250\s?ms$/);
    expect(formatMilliseconds(0, 'en')).toMatch(/^0\s?ms$/);
    expect(formatMilliseconds(999, 'en')).toMatch(/^999\s?ms$/);
    expect(formatMilliseconds(1000, 'en')).toMatch(/^1\s?sec$/);
    expect(formatMilliseconds(2540, 'en')).toMatch(/^2\.5\s?sec$/);
    expect(formatMilliseconds(15000, 'en')).toMatch(/^15\s?sec$/);
  });

  it('uses the digit signs of the language', () => {
    expect(formatMilliseconds(2540, 'de')).toMatch(/^2,5\s?Sek\.$/);
  });
});
