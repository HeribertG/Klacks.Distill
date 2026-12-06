// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** One change announced on the recovery way: its sign-in log kind, the passkey it removes, and when it may be done. */
export interface PendingSecurityChange {
  readonly kind: string;
  readonly passkeyId: string | null;
  readonly requestedUtc: string;
  readonly effectiveUtc: string;
}
