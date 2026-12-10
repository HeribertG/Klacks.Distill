// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { vaultDeviceOf, vaultOverviewOf } from '../../testing/vault.testing';
import { activeVaultDeviceIds, newlyPairedVaultDevice } from './vault-devices.helper';

describe('vault devices helper', () => {
  const active = vaultDeviceOf();
  const revoked = vaultDeviceOf({ id: 'device-3', revokedUtc: '2026-12-05T08:00:00Z' });
  const fresh = vaultDeviceOf({ id: 'device-4', name: 'Edge at home' });

  it('counts only browsers that are not revoked as active', () => {
    expect([...activeVaultDeviceIds(vaultOverviewOf({ devices: [active, revoked] }))]).toEqual(['device-1']);
  });

  it('finds the browser that became active since the earlier look, and none when nothing new is active', () => {
    const before = new Set(['device-1']);

    expect(newlyPairedVaultDevice(vaultOverviewOf({ devices: [active, revoked, fresh] }), before)).toEqual(fresh);
    expect(newlyPairedVaultDevice(vaultOverviewOf({ devices: [active, revoked] }), before)).toBeNull();
  });
});
