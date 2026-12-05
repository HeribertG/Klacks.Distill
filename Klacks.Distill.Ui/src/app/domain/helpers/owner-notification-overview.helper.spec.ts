// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { OwnerNotificationOverview } from '../models/owner-notifications/owner-notification-overview.interface';
import { hasChannelProblem, openCount, orderedGroups } from './owner-notification-overview.helper';

const overview = (change: Partial<OwnerNotificationOverview>): OwnerNotificationOverview => ({
  groups: [],
  channelState: 'Ready',
  telegramConfigured: true,
  securityAlertsReady: true,
  quietNow: false,
  nextAllowedUtc: null,
  ...change,
});

describe('owner notification overview helper', () => {
  it('orders the groups like the lines and drops empty and unknown ones', () => {
    const groups = [
      { kind: 'BudgetUsedUp' as const, count: 1, firstDueUtc: '2026-12-03T08:00:00Z', reported: false },
      { kind: 'DeadlineSoon' as const, count: 2, firstDueUtc: '2026-12-03T08:00:00Z', reported: true },
      { kind: 'SignInLost' as const, count: 0, firstDueUtc: '2026-12-03T08:00:00Z', reported: false },
      { kind: 'Unknown' as unknown as 'DeadlineSoon', count: 9, firstDueUtc: '2026-12-03T08:00:00Z', reported: false },
    ];

    expect(orderedGroups(overview({ groups })).map((group) => group.kind)).toEqual(['DeadlineSoon', 'BudgetUsedUp']);
    expect(openCount(overview({ groups }))).toBe(3);
  });

  it('counts nothing before the first answer', () => {
    expect(orderedGroups(null)).toEqual([]);
    expect(openCount(null)).toBe(0);
    expect(hasChannelProblem(null)).toBe(false);
  });

  it('sees a problem for a refused token and an unreachable chat only', () => {
    expect(hasChannelProblem(overview({ channelState: 'TokenRejected' }))).toBe(true);
    expect(hasChannelProblem(overview({ channelState: 'RecipientUnreachable' }))).toBe(true);
    expect(hasChannelProblem(overview({ channelState: 'Ready' }))).toBe(false);
    expect(hasChannelProblem(overview({ channelState: 'NotConfigured' }))).toBe(false);
  });
});
