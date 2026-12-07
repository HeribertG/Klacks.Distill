// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Closes the extension's local storage (pairing with the device token, unlock back-off) to everything but the extension's own
 * contexts. By default the browser also lets content scripts read local storage; the vault's content script and fill function never
 * do. Called at every start of the service worker; a browser that refuses must not stop the worker, so a failure is swallowed.
 * @param chromeApi - The extension API (injected for tests)
 */
export async function hardenLocalStorage(chromeApi: typeof chrome): Promise<void> {
  try {
    await chromeApi.storage.local.setAccessLevel({ accessLevel: 'TRUSTED_CONTEXTS' });
  } catch {
    return;
  }
}
