// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { formatTime } from '../../../domain/helpers/date-format.helper';
import { TimeOfDayPipe } from './time-of-day.pipe';

describe('TimeOfDayPipe', () => {
  const pipe = new TimeOfDayPipe();

  it('formats like the helper in the given language', () => {
    expect(pipe.transform('2026-11-26T08:30:00Z', 'de')).toBe(formatTime('2026-11-26T08:30:00Z', 'de'));
  });

  it('gives an empty text for null', () => {
    expect(pipe.transform(null, 'en')).toBe('');
  });
});
