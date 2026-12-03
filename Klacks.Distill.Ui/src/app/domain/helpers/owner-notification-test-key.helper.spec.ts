// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ownerNotificationOutcomeKey, ownerNotificationTestErrorKey } from './owner-notification-test-key.helper';

describe('owner notification test keys', () => {
  it.each([
    ['Delivered', 'notifications.test.delivered'],
    ['Ambiguous', 'notifications.test.ambiguous'],
    ['NotSent', 'notifications.test.not-sent'],
    ['TokenRejected', 'notifications.test.token-rejected'],
    ['RecipientUnreachable', 'notifications.test.recipient-unreachable'],
    ['Refused', 'notifications.test.refused'],
  ] as const)('names the outcome %s', (outcome, key) => {
    expect(ownerNotificationOutcomeKey(outcome)).toBe(key);
  });

  it('falls back to the refused text for an outcome it does not know', () => {
    expect(ownerNotificationOutcomeKey('Strange' as 'Refused')).toBe('notifications.test.refused');
  });

  it('names the refusals of the route', () => {
    expect(ownerNotificationTestErrorKey(409, null)).toBe('notifications.error.not-ready');
    expect(ownerNotificationTestErrorKey(429, 42)).toBe('notifications.error.cooldown');
    expect(ownerNotificationTestErrorKey(429, null)).toBe('notifications.error.cooldown-unknown');
    expect(ownerNotificationTestErrorKey(401, null)).toBeNull();
    expect(ownerNotificationTestErrorKey(0, null)).toBe('errors.unreachable');
    expect(ownerNotificationTestErrorKey(500, null)).toBe('errors.generic');
  });
});
