// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * One passkey of the owner as GET /api/session/passkeys lists it: never the credential id or the key. untrustedUntilUtc is the end of
 * the wait of a passkey added in a session signed in with a recovery code; null for a trusted one.
 */
export interface Passkey {
  readonly id: string;
  readonly label: string;
  readonly createdUtc: string;
  readonly lastUsedUtc: string | null;
  readonly untrustedUntilUtc: string | null;
}
