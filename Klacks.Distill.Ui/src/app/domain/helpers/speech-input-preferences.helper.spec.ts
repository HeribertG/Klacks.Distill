// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { bargeInOf, bargeInValue, clampPauseMs, pauseMsOf } from './speech-input-preferences.helper';

describe('speech input preferences', () => {
  it('keeps the pause between 500 and 3000 ms in steps of 100', () => {
    expect(clampPauseMs(1000)).toBe(1000);
    expect(clampPauseMs(100)).toBe(500);
    expect(clampPauseMs(9000)).toBe(3000);
    expect(clampPauseMs(1249)).toBe(1200);
    expect(clampPauseMs(1250)).toBe(1300);
  });

  it('falls back to 1000 ms for a value that is not a finite number', () => {
    expect(clampPauseMs(Number.NaN)).toBe(1000);
    expect(clampPauseMs(Number.POSITIVE_INFINITY)).toBe(1000);
  });

  it('reads the stored pause, and 1000 ms when nothing or garbage is stored', () => {
    expect(pauseMsOf('1500')).toBe(1500);
    expect(pauseMsOf('20')).toBe(500);
    expect(pauseMsOf(null)).toBe(1000);
    expect(pauseMsOf('')).toBe(1000);
    expect(pauseMsOf('loud')).toBe(1000);
  });

  it('reads speech interruption as off unless "on" is stored', () => {
    expect(bargeInOf('on')).toBe(true);
    expect(bargeInOf('off')).toBe(false);
    expect(bargeInOf(null)).toBe(false);
    expect(bargeInOf('true')).toBe(false);
    expect(bargeInValue(true)).toBe('on');
    expect(bargeInValue(false)).toBe('off');
  });
});
