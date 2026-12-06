// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { OwnerNotificationChannelStateName } from './owner-notification-channel-state.type';

export interface OwnerNotificationSettings {
  readonly telegramEnabled: boolean;
  readonly hasBotToken: boolean;
  readonly botUserName: string | null;
  readonly paired: boolean;
  readonly pairedUtc: string | null;
  readonly chatIdEnding: string | null;
  readonly language: string;
  readonly linkBaseUrl: string | null;
  readonly linkBaseUrlFixed: boolean;
  readonly channelState: OwnerNotificationChannelStateName;
  readonly lastSentUtc: string | null;
  readonly quietHours: string;
  readonly timeZoneId: string;
}
