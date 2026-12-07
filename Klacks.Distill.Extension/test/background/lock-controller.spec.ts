// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { LOCK_ALARM, LockController } from '../../src/background/lock-controller.js';
import type { UnlockedSession } from '../../src/background/unlocked-session.interface.js';
import { FakeChrome, settle } from '../fakes/fake-chrome.js';

const RAW_KEY_B64 = 'S0VZS0VZS0VZS0VZS0VZS0VZS0VZS0VZS0VZS0VZS0U=';
const session: UnlockedSession = { vaultId: '0f8fad5b-d9cb-469f-a165-70867728950e', keyVersion: 1, rawKeyB64: RAW_KEY_B64 };

let fake: FakeChrome;
let lock: LockController;

beforeEach(() => {
  fake = new FakeChrome();
  lock = new LockController(fake.api);
  lock.listen();
});

afterEach(() => {
  expect(fake.storage.local.json()).not.toContain(RAW_KEY_B64);
});

describe('lock controller', () => {
  it('1. keeps the unlocked key in session storage only and arms the auto-lock alarm', async () => {
    await lock.unlock(session);
    expect(fake.storage.session.dump()).toEqual({ unlocked: session });
    expect(fake.storage.local.dump()).toEqual({});
    expect(fake.alarms.active.get(LOCK_ALARM)).toEqual({ delayInMinutes: 15 });
    expect(await lock.current()).toEqual(session);
  });

  it('1. takes the locked sign away when the vault is unlocked', async () => {
    await fake.api.action.setBadgeText({ text: '!' });
    await lock.unlock(session);
    expect(fake.action.textOf()).toBe('');
    expect(fake.action.titleOf()).toBe('extName');
  });

  it('2. renews the alarm on use while unlocked and creates none while locked', async () => {
    await lock.touch();
    expect(fake.alarms.createdCount).toBe(0);
    await lock.unlock(session);
    await lock.touch();
    expect(fake.alarms.createdCount).toBe(2);
    expect(fake.alarms.active.size).toBe(1);
  });

  it('3. locks when the auto-lock alarm fires and ignores other alarms', async () => {
    await lock.unlock(session);
    await fake.storage.session.set({ pendingFill: { tabId: 1 } });
    fake.alarms.fire('some-other-alarm');
    await settle();
    expect(await lock.current()).toEqual(session);
    fake.alarms.fire(LOCK_ALARM);
    await settle();
    expect(fake.storage.session.dump()).toEqual({});
    expect(await lock.current()).toBeNull();
    expect(fake.action.textOf(undefined)).toBe('');
  });

  it('4. locks when the computer locks or goes idle, not when it becomes active', async () => {
    await lock.unlock(session);
    fake.idle.emit('active');
    await settle();
    expect(await lock.current()).toEqual(session);
    fake.idle.emit('locked');
    await settle();
    expect(await lock.current()).toBeNull();
    await lock.unlock(session);
    fake.idle.emit('idle');
    await settle();
    expect(await lock.current()).toBeNull();
  });

  it('counts the computer as idle only after the auto-lock time, not after the default minute', () => {
    expect(fake.idle.detectionIntervalSeconds).toBe(15 * 60);
  });

  it('5. clears the alarm when locked on demand', async () => {
    await lock.unlock(session);
    await lock.lock();
    expect(fake.alarms.active.size).toBe(0);
    expect(fake.storage.session.dump()).toEqual({});
  });

  it('6. shows the same state to a restarted service worker', async () => {
    await lock.unlock(session);
    const restarted = new LockController(fake.api);
    expect(await restarted.current()).toEqual(session);
    await restarted.lock();
    expect(await lock.current()).toBeNull();
  });

  it('treats a stored value of the wrong shape as locked', async () => {
    for (const broken of [null, 'text', { vaultId: 'v', keyVersion: '1', rawKeyB64: RAW_KEY_B64 }, { vaultId: 'v', keyVersion: 1 }]) {
      await fake.storage.session.set({ unlocked: broken });
      expect(await lock.current()).toBeNull();
    }
  });
});
