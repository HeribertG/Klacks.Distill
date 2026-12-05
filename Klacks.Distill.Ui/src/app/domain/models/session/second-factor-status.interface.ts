// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The answer of GET /api/session/second-factor: whether an authenticator is connected and since when, how many recovery codes are
 * still unused, and whether it may be removed (local mode only).
 */
export interface SecondFactorStatus {
  readonly totpEnabled: boolean;
  readonly totpEnrolledUtc: string | null;
  readonly recoveryCodesLeft: number;
  readonly canDisable: boolean;
}
