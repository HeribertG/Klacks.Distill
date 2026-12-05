// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The body of POST /api/session/login: the password and, when the owner has an authenticator or Distill runs in the internet mode,
 * either the current authenticator code or one recovery code (never both).
 */
export interface LoginRequest {
  readonly password: string;
  readonly totpCode?: string;
  readonly recoveryCode?: string;
}
