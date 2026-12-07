// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { beforeEach, describe, expect, it } from 'vitest';
import type { Pairing } from '../../src/background/pairing.interface.js';
import { clearPairing, loadPairing, markPairingInvalid, savePairing } from '../../src/background/session-store.js';
import { FakeChrome } from '../fakes/fake-chrome.js';

const pairing: Pairing = {
  distillOrigin: 'http://127.0.0.1:5080',
  deviceId: '7c9e6679-7425-40de-944b-e07fc1f90ae7',
  token: 'distill_vault_0123456789abcdef',
  invalid: false,
};

let fake: FakeChrome;

beforeEach(() => {
  fake = new FakeChrome();
});

describe('pairing store', () => {
  it('loads nothing before pairing', async () => {
    expect(await loadPairing(fake.api)).toBeNull();
  });

  it('round-trips the pairing through local storage', async () => {
    await savePairing(fake.api, pairing);
    expect(await loadPairing(fake.api)).toEqual(pairing);
    expect(fake.storage.local.dump()).toEqual({ pairing });
    expect(fake.storage.session.dump()).toEqual({});
  });

  it('marks the pairing invalid without losing the address', async () => {
    await savePairing(fake.api, pairing);
    await markPairingInvalid(fake.api);
    expect(await loadPairing(fake.api)).toEqual({ ...pairing, invalid: true });
  });

  it('does nothing when marking without a pairing', async () => {
    await markPairingInvalid(fake.api);
    expect(fake.storage.local.dump()).toEqual({});
  });

  it('forgets the pairing', async () => {
    await savePairing(fake.api, pairing);
    await clearPairing(fake.api);
    expect(await loadPairing(fake.api)).toBeNull();
  });

  it.each([
    ['text', 'pairing'],
    ['a missing token', { ...pairing, token: undefined }],
    ['a token of another kind', { ...pairing, token: 'session-cookie-value' }],
    ['an address with a path', { ...pairing, distillOrigin: 'http://127.0.0.1:5080/notes' }],
    ['an address that is not a Distill address', { ...pairing, distillOrigin: 'http://192.168.1.5:5080' }],
    ['a device id that is no GUID', { ...pairing, deviceId: 'device-1' }],
    ['a flag that is no boolean', { ...pairing, invalid: 'no' }],
  ])('loads %s as no pairing', async (_name, stored) => {
    await fake.storage.local.set({ pairing: stored });
    expect(await loadPairing(fake.api)).toBeNull();
  });
});
