// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Keeps the unlocked vault key in chrome.storage.session only and locks it: after the auto-lock time without use (one alarm, renewed
 * on every use), when the computer locks or goes idle for the same time, and on demand. Locking clears the whole session storage (key
 * and any pending fill) and the badge; unlocking clears the locked sign. State is read from storage on every call, so a restarted
 * service worker behaves the same.
 * @param chromeApi - The extension API (injected for tests)
 * @param session - The unlocked state to keep: vault id, key version and the raw key in Base64
 */
import { AUTO_LOCK_MINUTES } from '../shared/limits.js';
import { SESSION_KEYS } from '../shared/storage-keys.js';
import { clearBadge } from './badge.js';
import type { UnlockedSession } from './unlocked-session.interface.js';

export const LOCK_ALARM = 'distill-vault-lock';
const IDLE_STATES_THAT_LOCK: readonly string[] = ['locked', 'idle'];
const SECONDS_PER_MINUTE = 60;
const IDLE_AFTER_SECONDS = AUTO_LOCK_MINUTES * SECONDS_PER_MINUTE;

function isUnlockedSession(value: unknown): value is UnlockedSession {
  const candidate = value as Partial<UnlockedSession> | null;
  return (
    typeof candidate === 'object' &&
    candidate !== null &&
    typeof candidate.vaultId === 'string' &&
    typeof candidate.keyVersion === 'number' &&
    typeof candidate.rawKeyB64 === 'string'
  );
}

export class LockController {
  constructor(private readonly chromeApi: typeof chrome = chrome) {}

  listen(): void {
    this.chromeApi.idle.setDetectionInterval(IDLE_AFTER_SECONDS);
    this.chromeApi.alarms.onAlarm.addListener((alarm) => {
      if (alarm.name === LOCK_ALARM) void this.lock();
    });
    this.chromeApi.idle.onStateChanged.addListener((state) => {
      if (IDLE_STATES_THAT_LOCK.includes(state)) void this.lock();
    });
  }

  async unlock(session: UnlockedSession): Promise<void> {
    await this.chromeApi.storage.session.set({ [SESSION_KEYS.unlocked]: session });
    await this.arm();
    await clearBadge(this.chromeApi);
  }

  async current(): Promise<UnlockedSession | null> {
    const stored = await this.chromeApi.storage.session.get(SESSION_KEYS.unlocked);
    const value: unknown = stored[SESSION_KEYS.unlocked];
    return isUnlockedSession(value) ? value : null;
  }

  async touch(): Promise<void> {
    if ((await this.current()) !== null) await this.arm();
  }

  async lock(): Promise<void> {
    await this.chromeApi.storage.session.clear();
    await this.chromeApi.alarms.clear(LOCK_ALARM);
    await clearBadge(this.chromeApi);
  }

  private async arm(): Promise<void> {
    await this.chromeApi.alarms.clear(LOCK_ALARM);
    await this.chromeApi.alarms.create(LOCK_ALARM, { delayInMinutes: AUTO_LOCK_MINUTES });
  }
}
