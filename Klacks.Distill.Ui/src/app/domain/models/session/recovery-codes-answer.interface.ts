// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** The recovery codes as the API shows them exactly once (setup, set-up of the authenticator, renewal). */
export interface RecoveryCodesAnswer {
  readonly recoveryCodes: readonly string[];
}
