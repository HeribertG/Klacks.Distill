// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { OwnerNotificationChannelState } from '../../constants/owner-notifications.constants';

export type OwnerNotificationChannelStateName = (typeof OwnerNotificationChannelState)[keyof typeof OwnerNotificationChannelState];
