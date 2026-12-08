// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The answer to a new pairing code: the code, shown once, and the time it stops working.
 * @param code - The code in two groups, for example ABCD-EFGH
 * @param expiresUtc - When the code stops working (UTC)
 */
export interface VaultPairingCode {
  readonly code: string;
  readonly expiresUtc: string;
}
