// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The answer of GET /api/session/second-factor: whether an authenticator is connected and since when, how many recovery codes are
 * still unused, whether it may be removed (local mode only), and whether replacing it asks for a current code of it (always, except in
 * a session opened with a recovery code). passkeyCount is the number of passkeys (missing in the answer of an older API).
 */
export interface SecondFactorStatus {
  readonly totpEnabled: boolean;
  readonly totpEnrolledUtc: string | null;
  readonly recoveryCodesLeft: number;
  readonly canDisable: boolean;
  readonly replaceNeedsCurrentCode: boolean;
  readonly passkeyCount?: number;
}
