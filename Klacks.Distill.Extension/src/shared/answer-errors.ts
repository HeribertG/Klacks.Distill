// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The fixed words the service worker answers with when a command of an extension page is refused. A refusal of the Distill server is
 * passed on as the server's own one-word result (for example CodeInvalid) or as the kind of failure (network, conflict, invalid).
 */
export const ANSWER_ERRORS = {
  unknownMessage: 'unknown-message',
  invalidMessage: 'invalid-message',
  failed: 'failed',
  invalidAddress: 'invalid-address',
  missingPermission: 'missing-permission',
  notPaired: 'not-paired',
  pairingInvalid: 'pairing-invalid',
  locked: 'locked',
  needsUnlock: 'needs-unlock',
  wrongPassword: 'wrong-password',
  backoff: 'backoff',
  kdfRejected: 'kdf-rejected',
  vaultNotInitialized: 'vault-not-initialized',
  passwordTooShort: 'password-too-short',
  invalidEntry: 'invalid-entry',
  duplicateEntry: 'duplicate-entry',
  passwordRequired: 'password-required',
} as const;
