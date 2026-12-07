// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads and writes the pairing with Distill in local storage: the Distill origin, the device id, the device token and whether the
 * server has refused that token since. The token opens only the device routes, which hold ciphertext. A stored value of any other shape
 * counts as not paired.
 * @param chromeApi - The extension API (injected for tests)
 * @param pairing - The pairing to keep
 */
import { toDistillOrigin } from '../origin/origin-rules.js';
import { DEVICE_TOKEN_PREFIX } from '../shared/device-token.js';
import { isGuid } from '../shared/guid.js';
import { LOCAL_KEYS } from '../shared/storage-keys.js';
import type { Pairing } from './pairing.interface.js';

function isPairing(value: unknown): value is Pairing {
  const candidate = value as Partial<Pairing> | null;
  return (
    typeof candidate === 'object' &&
    candidate !== null &&
    typeof candidate.distillOrigin === 'string' &&
    toDistillOrigin(candidate.distillOrigin) === candidate.distillOrigin &&
    isGuid(candidate.deviceId) &&
    typeof candidate.token === 'string' &&
    candidate.token.startsWith(DEVICE_TOKEN_PREFIX) &&
    typeof candidate.invalid === 'boolean'
  );
}

export async function loadPairing(chromeApi: typeof chrome): Promise<Pairing | null> {
  const stored = await chromeApi.storage.local.get(LOCAL_KEYS.pairing);
  const value: unknown = stored[LOCAL_KEYS.pairing];
  return isPairing(value) ? value : null;
}

export async function savePairing(chromeApi: typeof chrome, pairing: Pairing): Promise<void> {
  await chromeApi.storage.local.set({ [LOCAL_KEYS.pairing]: pairing });
}

export async function markPairingInvalid(chromeApi: typeof chrome): Promise<void> {
  const pairing = await loadPairing(chromeApi);
  if (pairing !== null) await savePairing(chromeApi, { ...pairing, invalid: true });
}

export async function clearPairing(chromeApi: typeof chrome): Promise<void> {
  await chromeApi.storage.local.remove(LOCAL_KEYS.pairing);
}
