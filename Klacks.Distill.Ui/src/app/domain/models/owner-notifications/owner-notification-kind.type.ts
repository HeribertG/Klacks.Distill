// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { OwnerNotificationKind } from '../../constants/owner-notifications.constants';

export type OwnerNotificationKindName = (typeof OwnerNotificationKind)[keyof typeof OwnerNotificationKind];
