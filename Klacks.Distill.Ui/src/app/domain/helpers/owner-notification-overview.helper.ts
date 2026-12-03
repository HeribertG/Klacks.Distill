// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Readings of the overview for the bell: the groups of the known kinds in the fixed order of the lines, the sum of their counts
 * (the badge), and whether the channel has a problem the owner has to fix (a refused token or an unreachable chat).
 * @param overview - The overview of the last answer; null before the first one
 */
import {
  OWNER_NOTIFICATION_KIND_ORDER,
  OwnerNotificationChannelState,
} from '../constants/owner-notifications.constants';
import { OwnerNotificationGroup } from '../models/owner-notifications/owner-notification-group.interface';
import { OwnerNotificationOverview } from '../models/owner-notifications/owner-notification-overview.interface';

export function orderedGroups(overview: OwnerNotificationOverview | null): readonly OwnerNotificationGroup[] {
  if (overview === null) return [];
  return OWNER_NOTIFICATION_KIND_ORDER.flatMap((kind) => overview.groups.filter((group) => group.kind === kind && group.count > 0));
}

export function openCount(overview: OwnerNotificationOverview | null): number {
  return orderedGroups(overview).reduce((sum, group) => sum + group.count, 0);
}

export function hasChannelProblem(overview: OwnerNotificationOverview | null): boolean {
  return (
    overview !== null &&
    (overview.channelState === OwnerNotificationChannelState.TOKEN_REJECTED ||
      overview.channelState === OwnerNotificationChannelState.RECIPIENT_UNREACHABLE)
  );
}
