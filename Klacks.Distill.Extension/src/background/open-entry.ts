// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Opens the login of one vault entry after a click in Distill. The address to open comes only from the decrypted entry, never from
 * the page that asked: the entry is looked up by its id, its login address must be an HTTPS address, and the extension must already
 * hold the host permission for exactly that host. Then the login opens in a new tab next to Distill and a pending fill for that tab and
 * that exact origin is started. Nothing is opened while the vault is locked. The outcome is shown as the sign on the Distill tab.
 * @param chromeApi - The extension API (injected for tests)
 * @param vault - Looks up and decrypts the entry
 * @param fills - Starts the pending fill
 * @param entryId - The entry id the Distill page sent
 * @param distillTabId - The tab the click came from
 */
import { hostPattern, toServiceOrigin } from '../origin/origin-rules.js';
import { isGuid } from '../shared/guid.js';
import { clearBadge, setBadge } from './badge.js';
import type { FillCoordinator } from './fill-coordinator.js';
import type { VaultService } from './vault-service.js';

export async function openEntry(
  chromeApi: typeof chrome,
  vault: VaultService,
  fills: FillCoordinator,
  entryId: string,
  distillTabId: number,
): Promise<void> {
  if (!isGuid(entryId)) return setBadge(chromeApi, distillTabId, 'refused');
  const lookup = await vault.lookupSecret(entryId);
  if (lookup.status === 'locked') return setBadge(chromeApi, distillTabId, 'locked');
  if (lookup.status !== 'found') return setBadge(chromeApi, distillTabId, 'refused');
  const loginUrl = lookup.secret.loginUrl;
  const origin = toServiceOrigin(loginUrl);
  if (origin === null) return setBadge(chromeApi, distillTabId, 'refused');
  if (!(await chromeApi.permissions.contains({ origins: [hostPattern(origin)] }))) {
    return setBadge(chromeApi, distillTabId, 'missing-permission');
  }
  let tabId: number | undefined;
  try {
    tabId = (await chromeApi.tabs.create({ url: loginUrl, openerTabId: distillTabId, active: true })).id;
  } catch {
    tabId = undefined;
  }
  if (tabId === undefined) return setBadge(chromeApi, distillTabId, 'refused');
  await fills.startPending(tabId, entryId, origin);
  await clearBadge(chromeApi, distillTabId);
}
