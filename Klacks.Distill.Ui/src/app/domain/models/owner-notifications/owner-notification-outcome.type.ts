// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { OwnerNotificationOutcome } from '../../constants/owner-notifications.constants';

export type OwnerNotificationOutcomeName = (typeof OwnerNotificationOutcome)[keyof typeof OwnerNotificationOutcome];
