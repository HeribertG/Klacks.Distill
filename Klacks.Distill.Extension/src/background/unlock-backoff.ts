// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Slows down guessing of the vault password in this browser: from the allowed number of wrong passwords in a row on, unlocking is
 * refused for the back-off time, which doubles with every further wrong password up to a fixed ceiling. A block that ends does not
 * forget the failures; only a right password does. The state lives in local storage, because a lock and a browser restart clear the
 * session storage. The caller records attempts one after the other. It does nothing against guessing on a stolen copy of the wrapped
 * key; only the cost of the key derivation does.
 * @param chromeApi - The extension API (injected for tests)
 * @param now - The current time in milliseconds (injected for tests)
 */
import { UNLOCK_BACKOFF_MAX_MS, UNLOCK_BACKOFF_MS, UNLOCK_MAX_FAILURES } from '../shared/limits.js';
import { LOCAL_KEYS } from '../shared/storage-keys.js';
import type { UnlockBackoffState } from './unlock-backoff-state.interface.js';

const NO_FAILURES: UnlockBackoffState = { failures: 0, blockedUntil: 0 };
const DOUBLING = 2;

function blockMs(failures: number): number {
  return Math.min(UNLOCK_BACKOFF_MAX_MS, UNLOCK_BACKOFF_MS * DOUBLING ** (failures - UNLOCK_MAX_FAILURES));
}

function isState(value: unknown): value is UnlockBackoffState {
  const candidate = value as Partial<UnlockBackoffState> | null;
  return (
    typeof candidate === 'object' &&
    candidate !== null &&
    Number.isSafeInteger(candidate.failures) &&
    (candidate.failures as number) >= 0 &&
    typeof candidate.blockedUntil === 'number'
  );
}

export class UnlockBackoff {
  constructor(
    private readonly chromeApi: typeof chrome = chrome,
    private readonly now: () => number = Date.now,
  ) {}

  async remainingMs(): Promise<number> {
    return Math.max(0, (await this.load()).blockedUntil - this.now());
  }

  async recordFailure(): Promise<void> {
    const state = await this.load();
    const failures = state.failures + 1;
    const blockedUntil = failures >= UNLOCK_MAX_FAILURES ? this.now() + blockMs(failures) : state.blockedUntil;
    await this.save({ failures, blockedUntil });
  }

  async recordSuccess(): Promise<void> {
    await this.save(NO_FAILURES);
  }

  private async load(): Promise<UnlockBackoffState> {
    const stored = await this.chromeApi.storage.local.get(LOCAL_KEYS.unlockBackoff);
    const value: unknown = stored[LOCAL_KEYS.unlockBackoff];
    return isState(value) ? value : NO_FAILURES;
  }

  private async save(state: UnlockBackoffState): Promise<void> {
    await this.chromeApi.storage.local.set({ [LOCAL_KEYS.unlockBackoff]: state });
  }
}
