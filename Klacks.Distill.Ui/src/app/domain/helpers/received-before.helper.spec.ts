// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { receivedBeforeUtc } from './received-before.helper';

const NOW_MS = Date.UTC(2026, 10, 28, 12, 30, 0);

describe('receivedBeforeUtc', () => {
  it('gives no instant when no age is chosen', () => {
    expect(receivedBeforeUtc(null, NOW_MS)).toBeNull();
  });

  it.each<[number, string]>([
    [1, '2026-11-27T12:30:00.000Z'],
    [7, '2026-11-21T12:30:00.000Z'],
    [30, '2026-10-29T12:30:00.000Z'],
  ])('gives now minus %s days as a UTC instant with Z, never an offset', (days, expected) => {
    expect(receivedBeforeUtc(days, NOW_MS)).toBe(expected);
  });
});
