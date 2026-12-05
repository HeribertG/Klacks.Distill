// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** The body of the authenticator confirmation and removal: one current code. */
export interface TotpCodeRequest {
  readonly code: string;
}
