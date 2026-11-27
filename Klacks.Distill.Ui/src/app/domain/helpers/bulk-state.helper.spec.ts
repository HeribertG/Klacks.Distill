// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { bulkStateOf } from './bulk-state.helper';

describe('bulkStateOf', () => {
  it.each([
    [{ preChecked: false, promoted: true }, 'waiting'],
    [{ preChecked: true, promoted: false }, 'done'],
    [{ preChecked: false, promoted: false }, 'pending'],
    [{ preChecked: true, promoted: true }, 'done'],
  ] as const)('maps %j to %s', (item, expected) => {
    expect(bulkStateOf(item)).toBe(expected);
  });
});
