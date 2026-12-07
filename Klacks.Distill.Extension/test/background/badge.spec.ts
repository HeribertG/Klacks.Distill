// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { beforeEach, describe, expect, it } from 'vitest';
import { BADGE_TITLE_KEYS, clearBadge, setBadge } from '../../src/background/badge.js';
import type { BadgeKind } from '../../src/background/badge-kind.type.js';
import { FakeChrome } from '../fakes/fake-chrome.js';
import { readText } from '../guards/project-files.js';

const TAB_ID = 7;

let fake: FakeChrome;

beforeEach(() => {
  fake = new FakeChrome();
});

describe('badge', () => {
  it.each([
    ['filled', '✓', 'badgeFilled'],
    ['locked', '!', 'badgeLocked'],
    ['refused', '×', 'badgeRefused'],
    ['missing-permission', '!', 'badgeMissingPermission'],
  ] as const)('shows %s as %s on that tab only, with its translated title', async (kind: BadgeKind, text, titleKey) => {
    await setBadge(fake.api, TAB_ID, kind);
    expect(fake.action.texts).toEqual([{ tabId: TAB_ID, value: text }]);
    expect(fake.action.titles).toEqual([{ tabId: TAB_ID, value: titleKey }]);
    expect(fake.action.colors.length).toBe(1);
    expect(fake.action.colors[0]?.tabId).toBe(TAB_ID);
    expect(fake.action.colors[0]?.value).toMatch(/^#[0-9a-f]{6}$/);
  });

  it('shows the locked sign on every tab when no tab is named, so it is seen on the tab the link opened in', async () => {
    await setBadge(fake.api, null, 'locked');
    expect(fake.action.texts).toEqual([{ tabId: undefined, value: '!' }]);
    expect(fake.action.titles).toEqual([{ tabId: undefined, value: 'badgeLocked' }]);
    expect(fake.action.colors[0]?.tabId).toBeUndefined();
  });

  it('clears the badge of one tab or of the whole extension', async () => {
    await setBadge(fake.api, TAB_ID, 'filled');
    await clearBadge(fake.api, TAB_ID);
    expect(fake.action.textOf(TAB_ID)).toBe('');
    expect(fake.action.titleOf(TAB_ID)).toBe('extName');
    await clearBadge(fake.api);
    expect(fake.action.textOf(undefined)).toBe('');
    expect(fake.action.texts.at(-1)).toEqual({ tabId: undefined, value: '' });
  });

  it('does not fail when the tab is already gone', async () => {
    fake.action.setBadgeText = async () => {
      throw new Error('No tab with id: 7.');
    };
    await expect(setBadge(fake.api, TAB_ID, 'filled')).resolves.toBeUndefined();
    await expect(clearBadge(fake.api, TAB_ID)).resolves.toBeUndefined();
  });

  it('has a translation for every badge title in every language', () => {
    for (const locale of ['de', 'en', 'fr', 'it']) {
      const messages = JSON.parse(readText(`static/_locales/${locale}/messages.json`)) as Record<string, unknown>;
      for (const key of Object.values(BADGE_TITLE_KEYS)) expect(Object.keys(messages)).toContain(key);
    }
  });
});
