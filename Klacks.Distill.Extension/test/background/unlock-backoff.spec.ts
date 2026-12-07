// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { beforeEach, describe, expect, it } from 'vitest';
import { UnlockBackoff } from '../../src/background/unlock-backoff.js';
import { FakeChrome } from '../fakes/fake-chrome.js';

const START = 1_800_000_000_000;

let fake: FakeChrome;
let time: number;
let backoff: UnlockBackoff;

async function fail(times: number): Promise<void> {
  for (let attempt = 0; attempt < times; attempt += 1) await backoff.recordFailure();
}

beforeEach(() => {
  fake = new FakeChrome();
  time = START;
  backoff = new UnlockBackoff(fake.api, () => time);
});

describe('unlock back-off', () => {
  it('allows the next attempt after four failures', async () => {
    await fail(4);
    expect(await backoff.remainingMs()).toBe(0);
  });

  it('blocks for a minute after the fifth failure', async () => {
    await fail(5);
    expect(await backoff.remainingMs()).toBe(60_000);
    time = START + 59_999;
    expect(await backoff.remainingMs()).toBe(1);
    time = START + 60_000;
    expect(await backoff.remainingMs()).toBe(0);
  });

  it.each([
    [6, 2 * 60_000],
    [7, 4 * 60_000],
    [8, 8 * 60_000],
    [10, 32 * 60_000],
    [11, 60 * 60_000],
    [12, 60 * 60_000],
    [80, 60 * 60_000],
    [2_000, 60 * 60_000],
  ])('blocks longer after every further failure: after failure %d for %d ms, never longer than an hour', async (failures, blockedMs) => {
    await fail(failures - 1);
    time = START + 10 * 60 * 60_000;
    await fail(1);
    expect(await backoff.remainingMs()).toBe(blockedMs);
  });

  it('does not start counting again when a block ends: only a success forgets the failures', async () => {
    await fail(5);
    time = START + 60_000;
    expect(await backoff.remainingMs()).toBe(0);
    await fail(1);
    expect(await backoff.remainingMs()).toBe(2 * 60_000);
    await backoff.recordSuccess();
    await fail(4);
    expect(await backoff.remainingMs()).toBe(0);
  });

  it('forgets the failures after a success', async () => {
    await fail(4);
    await backoff.recordSuccess();
    await fail(4);
    expect(await backoff.remainingMs()).toBe(0);
  });

  it('keeps its state in local storage, so a lock or a restarted worker does not reset it', async () => {
    await fail(5);
    await fake.storage.session.clear();
    const restarted = new UnlockBackoff(fake.api, () => time);
    expect(await restarted.remainingMs()).toBe(60_000);
    expect(fake.storage.local.dump()).toEqual({ unlockBackoff: { failures: 5, blockedUntil: START + 60_000 } });
  });

  it.each([
    ['a negative count', { failures: -1_000, blockedUntil: 0 }],
    ['a count that is no whole number', { failures: 0.5, blockedUntil: 0 }],
  ])('does not let %s in the stored value buy extra attempts: it counts from zero', async (_name, stored) => {
    await fake.storage.local.set({ unlockBackoff: stored });
    await fail(4);
    expect(await backoff.remainingMs()).toBe(0);
    await fail(1);
    expect(await backoff.remainingMs()).toBe(60_000);
  });

  it('treats a stored value of the wrong shape as no failures', async () => {
    await fake.storage.local.set({ unlockBackoff: { failures: 'many', blockedUntil: null } });
    expect(await backoff.remainingMs()).toBe(0);
  });
});
