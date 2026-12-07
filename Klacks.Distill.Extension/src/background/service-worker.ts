// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The service worker of the vault extension: wiring only. Every listener is registered synchronously at start, so the browser can wake
 * the worker for any of them; all state lives in the extension's storage, never in this file. Local storage is closed to content
 * scripts first, at every start.
 */
import { VaultApi } from '../api/vault-api.js';
import { FillCoordinator } from './fill-coordinator.js';
import { LockController } from './lock-controller.js';
import { openEntry } from './open-entry.js';
import { Router } from './router.js';
import { hardenLocalStorage } from './storage-hardening.js';
import { UnlockBackoff } from './unlock-backoff.js';
import { VaultService } from './vault-service.js';

const FILL_COMMAND = 'fill-current-tab';

void hardenLocalStorage(chrome);

const lock = new LockController(chrome);
lock.listen();
const vault = new VaultService(chrome, lock, new UnlockBackoff(chrome), (distillOrigin, token) => new VaultApi(distillOrigin, token));
const fills = new FillCoordinator(chrome, lock, (entryId) => vault.loadSecret(entryId));
fills.listen();
const router = new Router(chrome, lock, vault, fills, (serviceKey, url, distillTabId) =>
  openEntry(chrome, vault, fills, serviceKey, url, distillTabId),
);

chrome.runtime.onMessage.addListener((message: unknown, sender, sendResponse) => {
  void router.handle(message, sender).then(sendResponse, () => sendResponse(undefined));
  return true;
});

chrome.commands.onCommand.addListener((command, tab) => {
  if (command !== FILL_COMMAND || tab === undefined) return;
  void lock.touch().then(() => fills.fillActiveTab(tab, (origin) => vault.findEntryByOrigin(origin)));
});

chrome.runtime.onInstalled.addListener(() => void vault.reconcileContentScript());
chrome.runtime.onStartup.addListener(() => void vault.reconcileContentScript());
