// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Decides about one "open" click in Distill. The page proposes a service key and the address of the note's link; it never chooses
 * where anything is filled. The extension opens the link itself only when all of this holds: the address is a plain HTTPS address,
 * the vault is unlocked, an entry for that service decrypts, the exact origin of the address is one of the site origins stored inside
 * that entry, the extension holds the host permission for exactly the login host, and the decision was reached within the time the
 * page waits for it. Then the address opens in a new tab next to Distill and a pending fill for that tab is queued; the answer does
 * not wait for that queue, which may be busy looking at an earlier tab. In every other
 * case nothing is opened and the answer is false, so the page's own link opens as it always did. A locked vault never blocks a link;
 * it only shows the locked sign, on every tab, when an entry for that service exists. The answer is given before that sign is worked
 * out, so an ordinary link is not delayed.
 * @param chromeApi - The extension API (injected for tests)
 * @param vault - Looks up and decrypts the entry of the service
 * @param fills - Starts the pending fill
 * @param serviceKey - The service key the Distill page proposed
 * @param url - The link address the Distill page proposed (untrusted)
 * @param distillTabId - The tab the click came from
 * @param now - The current time in milliseconds (injected for tests)
 * @returns True when the extension opened the link itself
 */
import { hostPattern, toServiceOrigin } from '../origin/origin-rules.js';
import { OPEN_DECISION_MAX_MS } from '../shared/limits.js';
import { setBadge } from './badge.js';
import type { FillCoordinator } from './fill-coordinator.js';
import type { VaultService } from './vault-service.js';

const EVERY_TAB = null;

async function showLockedSign(chromeApi: typeof chrome, vault: VaultService, serviceKey: string): Promise<void> {
  if (await vault.hasEntryFor(serviceKey)) await setBadge(chromeApi, EVERY_TAB, 'locked');
}

export async function openEntry(
  chromeApi: typeof chrome,
  vault: VaultService,
  fills: FillCoordinator,
  serviceKey: string,
  url: string,
  distillTabId: number,
  now: () => number = Date.now,
): Promise<boolean> {
  const startedAt = now();
  const targetOrigin = toServiceOrigin(url);
  if (targetOrigin === null) return false;
  const lookup = await vault.lookupByService(serviceKey);
  if (lookup.status === 'locked') {
    void showLockedSign(chromeApi, vault, serviceKey).catch(() => undefined);
    return false;
  }
  if (lookup.status !== 'found') return false;
  const { loginUrl, siteOrigins } = lookup.secret;
  const loginOrigin = toServiceOrigin(loginUrl);
  if (loginOrigin === null || !siteOrigins.includes(targetOrigin)) return false;
  if (!(await chromeApi.permissions.contains({ origins: [hostPattern(loginOrigin)] }))) {
    void setBadge(chromeApi, distillTabId, 'missing-permission');
    return false;
  }
  if (now() - startedAt > OPEN_DECISION_MAX_MS) return false;
  let tabId: number | undefined;
  try {
    tabId = (await chromeApi.tabs.create({ url: new URL(url).href, openerTabId: distillTabId, active: true })).id;
  } catch {
    tabId = undefined;
  }
  if (tabId === undefined) return false;
  void fills.startPending(tabId, lookup.entryId, loginUrl, siteOrigins).catch(() => undefined);
  return true;
}
