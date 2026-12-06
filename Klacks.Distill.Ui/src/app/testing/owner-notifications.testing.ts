// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Builders of the notification answers the specs flush: the stored settings (a ready, paired bot unless a field is changed) and
 * the overview of the bell.
 */
import { OwnerNotificationOverview } from '../domain/models/owner-notifications/owner-notification-overview.interface';
import { OwnerNotificationSettings } from '../domain/models/owner-notifications/owner-notification-settings.interface';

export const ownerNotificationSettingsOf = (change: Partial<OwnerNotificationSettings> = {}): OwnerNotificationSettings => ({
  telegramEnabled: true,
  hasBotToken: true,
  botUserName: 'my_distill_bot',
  paired: true,
  pairedUtc: '2026-12-03T09:00:00Z',
  chatIdEnding: '4711',
  language: 'de',
  linkBaseUrl: 'http://127.0.0.1:5080',
  linkBaseUrlFixed: false,
  channelState: 'Ready',
  lastSentUtc: null,
  quietHours: '22:00-07:00',
  timeZoneId: 'Europe/Zurich',
  ...change,
});

export const noBotSettings = (change: Partial<OwnerNotificationSettings> = {}): OwnerNotificationSettings =>
  ownerNotificationSettingsOf({
    telegramEnabled: false,
    hasBotToken: false,
    botUserName: null,
    paired: false,
    pairedUtc: null,
    chatIdEnding: null,
    language: 'de',
    linkBaseUrl: null,
    channelState: 'NotConfigured',
    ...change,
  });

export const ownerNotificationOverviewOf = (change: Partial<OwnerNotificationOverview> = {}): OwnerNotificationOverview => ({
  groups: [],
  channelState: 'Ready',
  telegramConfigured: true,
  securityAlertsReady: true,
  quietNow: false,
  nextAllowedUtc: null,
  ...change,
});
