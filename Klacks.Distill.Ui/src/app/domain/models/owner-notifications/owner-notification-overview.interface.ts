// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { OwnerNotificationChannelStateName } from './owner-notification-channel-state.type';
import { OwnerNotificationGroup } from './owner-notification-group.interface';

export interface OwnerNotificationOverview {
  readonly groups: readonly OwnerNotificationGroup[];
  readonly channelState: OwnerNotificationChannelStateName;
  readonly telegramConfigured: boolean;
  readonly securityAlertsReady: boolean;
  readonly quietNow: boolean;
  readonly nextAllowedUtc: string | null;
}
