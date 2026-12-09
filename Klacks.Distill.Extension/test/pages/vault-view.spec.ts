// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { describe, expect, it } from 'vitest';
import { vaultView } from '../../src/pages/vault-view.js';

describe('vault view', () => {
  it.each([
    ['unpaired', null, 'unpaired'],
    ['pairing-invalid', true, 'pairing-invalid'],
    ['locked', false, 'no-vault'],
    ['locked', true, 'locked'],
    ['locked', null, 'locked'],
    ['unlocked', true, 'unlocked'],
  ] as const)('shows the state %s with initialised %s as %s', (state, initialized, view) => {
    expect(vaultView({ state, distillOrigin: null, initialized, backoffMs: 0 })).toBe(view);
  });
});
