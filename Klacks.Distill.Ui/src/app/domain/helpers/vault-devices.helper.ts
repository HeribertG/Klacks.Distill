// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Tells which paired browsers of the vault overview are active (not revoked), and which browser became active since an earlier
 * look: the sign that a pairing code was just used.
 * @param overview - The vault overview as the API answered it
 * @param activeBefore - The ids of the browsers that were active at the earlier look
 */
import { VaultDeviceSummary } from '../models/vault/vault-device-summary.interface';
import { VaultOverview } from '../models/vault/vault-overview.interface';

export function activeVaultDeviceIds(overview: VaultOverview): ReadonlySet<string> {
  return new Set(overview.devices.filter((device) => device.revokedUtc === null).map((device) => device.id));
}

export function newlyPairedVaultDevice(overview: VaultOverview, activeBefore: ReadonlySet<string>): VaultDeviceSummary | null {
  return overview.devices.find((device) => device.revokedUtc === null && !activeBefore.has(device.id)) ?? null;
}
