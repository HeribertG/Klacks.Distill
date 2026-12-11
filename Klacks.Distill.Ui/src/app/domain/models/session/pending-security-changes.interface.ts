// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { PendingSecurityChange } from './pending-security-change.interface';
import { SignInCancelNotice } from './sign-in-cancel-notice.interface';

/**
 * GET /api/session/pending-changes: whether this session is restricted to the recovery way, every change that waits, and what the
 * sign-in of this session cancelled until the owner confirms it (F47; missing from an older API).
 */
export interface PendingSecurityChanges {
  readonly recoveryRestricted: boolean;
  readonly changes: readonly PendingSecurityChange[];
  readonly cancelledAtSignIn?: readonly SignInCancelNotice[];
}
