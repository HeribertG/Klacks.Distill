// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The body of POST /api/session/setup. In the internet mode the setup also names the waiting authenticator (enrolmentId from
 * POST /api/session/setup/authenticator) and a current code of it.
 */
export interface SetupRequest {
  readonly password: string;
  readonly setupCode?: string;
  readonly enrolmentId?: string;
  readonly totpCode?: string;
}
