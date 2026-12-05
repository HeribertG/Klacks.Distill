// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** The body of POST /api/session/step-up: the password and, with an authenticator, its current code. */
export interface StepUpRequest {
  readonly password: string;
  readonly totpCode?: string;
}
