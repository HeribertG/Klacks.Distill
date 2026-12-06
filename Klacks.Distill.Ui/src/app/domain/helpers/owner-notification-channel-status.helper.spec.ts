// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { OwnerNotificationSettings } from '../models/owner-notifications/owner-notification-settings.interface';
import { isChannelProblem, ownerNotificationChannelStatusKey } from './owner-notification-channel-status.helper';

const settings = (change: Partial<OwnerNotificationSettings>): OwnerNotificationSettings => ({
  telegramEnabled: false,
  hasBotToken: false,
  botUserName: null,
  paired: false,
  pairedUtc: null,
  chatIdEnding: null,
  language: 'de',
  linkBaseUrl: null,
  linkBaseUrlFixed: false,
  channelState: 'NotConfigured',
  lastSentUtc: null,
  quietHours: '22:00-07:00',
  timeZoneId: 'Europe/Zurich',
  ...change,
});

describe('ownerNotificationChannelStatusKey', () => {
  it.each([
    [{}, 'notifications.state.not-configured'],
    [{ hasBotToken: true }, 'notifications.state.no-recipient'],
    [{ hasBotToken: true, paired: true, channelState: 'Ready' as const }, 'notifications.state.ready-off'],
    [{ hasBotToken: true, paired: true, channelState: 'Ready' as const, telegramEnabled: true }, 'notifications.state.ready'],
    [{ hasBotToken: true, paired: true, channelState: 'TokenRejected' as const, telegramEnabled: true }, 'notifications.state.token-rejected'],
    [{ hasBotToken: true, paired: true, channelState: 'RecipientUnreachable' as const }, 'notifications.state.recipient-unreachable'],
  ])('reads %j', (change, key) => {
    expect(ownerNotificationChannelStatusKey(settings(change))).toBe(key);
  });
});

describe('isChannelProblem', () => {
  it.each([
    ['TokenRejected' as const, true],
    ['RecipientUnreachable' as const, true],
    ['Ready' as const, false],
    ['NotConfigured' as const, false],
  ])('reads %s', (state, problem) => {
    expect(isChannelProblem(state)).toBe(problem);
  });
});
