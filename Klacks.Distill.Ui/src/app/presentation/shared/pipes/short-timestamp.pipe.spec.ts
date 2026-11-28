// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { formatShortTimestamp } from '../../../domain/helpers/date-format.helper';
import { ShortTimestampPipe } from './short-timestamp.pipe';

describe('ShortTimestampPipe', () => {
  const pipe = new ShortTimestampPipe();
  const now = Date.UTC(2026, 10, 28, 12, 0);

  it('formats like the helper in the given language', () => {
    expect(pipe.transform('2026-11-26T08:30:00Z', 'de', now)).toBe(formatShortTimestamp('2026-11-26T08:30:00Z', 'de', now));
  });

  it('gives an empty text for null', () => {
    expect(pipe.transform(null, 'en', now)).toBe('');
  });
});
