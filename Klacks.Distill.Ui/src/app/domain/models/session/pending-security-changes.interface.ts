// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { PendingSecurityChange } from './pending-security-change.interface';

/** GET /api/session/pending-changes: whether this session is restricted to the recovery way, and every change that waits. */
export interface PendingSecurityChanges {
  readonly recoveryRestricted: boolean;
  readonly changes: readonly PendingSecurityChange[];
}
