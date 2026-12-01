// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { noteRateLimitedText } from './note-rate-limited-text.helper';

describe('noteRateLimitedText', () => {
  it('names no time when the wait is unknown', () => {
    expect(noteRateLimitedText(null)).toEqual({ messageKey: 'notes.open-error.rate-limited' });
  });

  it('has its own text for one second', () => {
    expect(noteRateLimitedText(1)).toEqual({ messageKey: 'notes.open-error.rate-limited-second' });
  });

  it.each([2, 45, 90])('counts %i seconds in seconds', (seconds) => {
    expect(noteRateLimitedText(seconds)).toEqual({ messageKey: 'notes.open-error.rate-limited-seconds', messageParams: { count: seconds } });
  });

  it.each([
    [91, 2],
    [120, 2],
    [121, 3],
    [600, 10],
    [3599, 60],
    [3600, 60],
  ])('counts %i seconds as %i minutes, rounded up', (seconds, minutes) => {
    expect(noteRateLimitedText(seconds)).toEqual({ messageKey: 'notes.open-error.rate-limited-minutes', messageParams: { count: minutes } });
  });
});
