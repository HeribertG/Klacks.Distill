// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { OwnerNotificationKindName } from './owner-notification-kind.type';

export interface OwnerNotificationGroup {
  readonly kind: OwnerNotificationKindName;
  readonly count: number;
  readonly firstDueUtc: string;
  readonly reported: boolean;
}
