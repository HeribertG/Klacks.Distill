// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { describe, expect, it } from 'vitest';
import { hardenLocalStorage } from '../../src/background/storage-hardening.js';
import { FakeChrome } from '../fakes/fake-chrome.js';

describe('storage hardening', () => {
  it('closes local storage to everything but the extension itself and leaves session storage alone', async () => {
    const fake = new FakeChrome();
    await hardenLocalStorage(fake.api);
    expect(fake.storage.local.accessLevels).toEqual([{ accessLevel: 'TRUSTED_CONTEXTS' }]);
    expect(fake.storage.session.accessLevels).toEqual([]);
  });

  it('never fails the start of the service worker when the browser refuses', async () => {
    const fake = new FakeChrome();
    fake.storage.local.accessLevelError = new Error('not supported');
    await expect(hardenLocalStorage(fake.api)).resolves.toBeUndefined();
  });
});
