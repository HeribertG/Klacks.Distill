// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { formatTimestamp } from '../../../domain/helpers/date-format.helper';
import { TimestampPipe } from './timestamp.pipe';

describe('TimestampPipe', () => {
  const pipe = new TimestampPipe();

  it('formats like the helper in the given language', () => {
    expect(pipe.transform('2026-11-26T08:30:00Z', 'de')).toBe(formatTimestamp('2026-11-26T08:30:00Z', 'de'));
    expect(pipe.transform('2026-11-26T08:30:00Z', 'en')).toContain('2026');
  });

  it('gives an empty text for null', () => {
    expect(pipe.transform(null, 'en')).toBe('');
  });
});
