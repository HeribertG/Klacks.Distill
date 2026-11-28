// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { dashboardNote } from '../../testing/dashboard.testing';
import { countNotesPerAccount } from './notes-per-account.helper';

describe('countNotesPerAccount', () => {
  it('counts the notes of each account and knows no account without notes', () => {
    const counts = countNotesPerAccount([
      dashboardNote('a', '2026-11-28T10:00:00Z', { sourceAccountId: 'x' }),
      dashboardNote('b', '2026-11-28T10:00:00Z', { sourceAccountId: 'y' }),
      dashboardNote('c', '2026-11-28T10:00:00Z', { sourceAccountId: 'x' }),
    ]);

    expect(counts.get('x')).toBe(2);
    expect(counts.get('y')).toBe(1);
    expect(counts.get('z')).toBeUndefined();
  });
});
