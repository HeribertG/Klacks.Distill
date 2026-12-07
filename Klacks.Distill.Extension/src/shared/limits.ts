// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The fixed numbers of the vault extension: the one key derivation and its allowed iteration range (default 1,000,000, floor 600,000,
 * ceiling 10,000,000, mirrored from the server), byte lengths of salt, AES-GCM nonce, vault key and wrapped key, the plaintext and
 * ciphertext limits of one entry, how long the vault stays unlocked without use, the unlock back-off, how long a fill waits, and how
 * long one request to Distill may take.
 */
export const KDF_ALGORITHM = 'PBKDF2-SHA256';
export const KDF_DEFAULT_ITERATIONS = 1_000_000;
export const KDF_MIN_ITERATIONS = 600_000;
export const KDF_MAX_ITERATIONS = 10_000_000;
export const SALT_BYTES = 16;
export const IV_BYTES = 12;
export const VAULT_KEY_BYTES = 32;
export const VAULT_KEY_BITS = 256;
export const WRAPPED_KEY_BYTES = 48;
export const MIN_ENTRY_CIPHERTEXT_BYTES = 17;
export const MAX_ENTRY_CIPHERTEXT_BYTES = 4096;
export const GCM_TAG_BYTES = 16;
export const MAX_ENTRY_PLAINTEXT_BYTES = MAX_ENTRY_CIPHERTEXT_BYTES - GCM_TAG_BYTES;
export const MAX_USERNAME_LENGTH = 256;
export const MAX_PASSWORD_LENGTH = 1024;
export const MIN_VAULT_PASSWORD_LENGTH = 12;
export const AUTO_LOCK_MINUTES = 15;
export const UNLOCK_MAX_FAILURES = 5;
export const UNLOCK_BACKOFF_MS = 60_000;
export const UNLOCK_BACKOFF_MAX_MS = 3_600_000;
export const PENDING_FILL_TIMEOUT_MS = 60_000;
export const FILL_WAIT_MS = 8_000;
export const FILL_POLL_MS = 250;
export const MAX_DEVICE_NAME_LENGTH = 60;
export const MAX_PAIRING_CODE_INPUT_LENGTH = 32;
export const MAX_SITE_ORIGINS = 8;
export const OPEN_DECISION_MAX_MS = 1_500;
export const MAX_TARGET_URL_LENGTH = 2_048;
export const API_TIMEOUT_MS = 15_000;
