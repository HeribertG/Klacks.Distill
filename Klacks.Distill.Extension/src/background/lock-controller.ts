// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Keeps the unlocked vault key in chrome.storage.session only and locks it: after the auto-lock time without use, when the computer
 * locks or goes idle for the same time, and on demand. The auto-lock has two lines: one alarm, replaced on every use, and an end of
 * validity stored next to the key, checked on every read, so a key is never used after its time even when the alarm did not fire. A
 * key without a valid end counts as locked, and a vault whose alarm cannot be armed is locked again at once. Locking clears the whole
 * session storage (key and any pending fill) and the badge; unlocking clears the locked sign. State is read from storage on every
 * call, so a restarted service worker behaves the same.
 * @param chromeApi - The extension API (injected for tests)
 * @param now - The current time in milliseconds (injected for tests)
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
const MS_PER_SECOND = 1000;
const AUTO_LOCK_MS = IDLE_AFTER_SECONDS * MS_PER_SECOND;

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
  constructor(
    private readonly chromeApi: typeof chrome = chrome,
    private readonly now: () => number = Date.now,
  ) {}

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
    await this.chromeApi.storage.session.set({ [SESSION_KEYS.unlocked]: session, [SESSION_KEYS.unlockedUntil]: this.end() });
    try {
      await this.arm();
    } catch (error) {
      await this.lock();
      throw error;
    }
    await clearBadge(this.chromeApi);
  }

  async current(): Promise<UnlockedSession | null> {
    const stored = await this.chromeApi.storage.session.get([SESSION_KEYS.unlocked, SESSION_KEYS.unlockedUntil]);
    const value: unknown = stored[SESSION_KEYS.unlocked];
    if (!isUnlockedSession(value)) return null;
    const until: unknown = stored[SESSION_KEYS.unlockedUntil];
    if (typeof until === 'number' && this.now() < until) return value;
    await this.lock();
    return null;
  }

  async touch(): Promise<void> {
    if ((await this.current()) === null) return;
    await this.chromeApi.storage.session.set({ [SESSION_KEYS.unlockedUntil]: this.end() });
    await this.arm();
  }

  async lock(): Promise<void> {
    await this.chromeApi.storage.session.clear();
    await this.chromeApi.alarms.clear(LOCK_ALARM);
    await clearBadge(this.chromeApi);
  }

  private end(): number {
    return this.now() + AUTO_LOCK_MS;
  }

  private async arm(): Promise<void> {
    await this.chromeApi.alarms.create(LOCK_ALARM, { delayInMinutes: AUTO_LOCK_MINUTES });
  }
}
