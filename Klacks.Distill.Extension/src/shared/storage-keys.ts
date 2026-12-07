// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The keys of the extension's two storage areas. Local storage survives restarts and holds the pairing (Distill address, device id,
 * device token, which opens only ciphertext) and the unlock back-off. Session storage lives in memory only, is not readable by content
 * scripts and is cleared on lock and on browser exit; it holds the unlocked vault key and a pending fill (never a login secret).
 */
export const LOCAL_KEYS = {
  pairing: 'pairing',
  unlockBackoff: 'unlockBackoff',
} as const;

export const SESSION_KEYS = {
  unlocked: 'unlocked',
  unlockedUntil: 'unlockedUntil',
  pendingFill: 'pendingFill',
} as const;
