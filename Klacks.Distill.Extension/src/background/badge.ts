// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The small visible sign on the extension's toolbar icon: a mark, a colour and a translated tooltip for one tab after a fill, a refusal,
 * a link opened while the vault is locked or a missing host permission. It is the only thing the extension ever shows outside its own
 * pages; nothing is drawn into a web page. A tab that is already closed is ignored.
 * @param chromeApi - The extension API (injected for tests)
 * @param tabId - The tab the sign belongs to; null (or, when clearing, no value) means every tab
 * @param kind - What happened
 */
import type { BadgeKind } from './badge-kind.type.js';

const NO_TEXT = '';
const DEFAULT_TITLE_KEY = 'extName';
const BADGE_TEXTS: Readonly<Record<BadgeKind, string>> = {
  filled: '✓',
  locked: '!',
  refused: '×',
  'missing-permission': '!',
};
const BADGE_COLORS: Readonly<Record<BadgeKind, string>> = {
  filled: '#2e7d32',
  locked: '#ef6c00',
  refused: '#c62828',
  'missing-permission': '#ef6c00',
};

export const BADGE_TITLE_KEYS: Readonly<Record<BadgeKind, string>> = {
  filled: 'badgeFilled',
  locked: 'badgeLocked',
  refused: 'badgeRefused',
  'missing-permission': 'badgeMissingPermission',
};

export async function setBadge(chromeApi: typeof chrome, tabId: number | null, kind: BadgeKind): Promise<void> {
  const target = tabId === null ? {} : { tabId };
  try {
    await chromeApi.action.setBadgeBackgroundColor({ color: BADGE_COLORS[kind], ...target });
    await chromeApi.action.setBadgeText({ text: BADGE_TEXTS[kind], ...target });
    await chromeApi.action.setTitle({ title: chromeApi.i18n.getMessage(BADGE_TITLE_KEYS[kind]), ...target });
  } catch {
    return;
  }
}

export async function clearBadge(chromeApi: typeof chrome, tabId?: number): Promise<void> {
  const target = tabId === undefined ? {} : { tabId };
  try {
    await chromeApi.action.setBadgeText({ text: NO_TEXT, ...target });
    await chromeApi.action.setTitle({ title: chromeApi.i18n.getMessage(DEFAULT_TITLE_KEY), ...target });
  } catch {
    return;
  }
}
