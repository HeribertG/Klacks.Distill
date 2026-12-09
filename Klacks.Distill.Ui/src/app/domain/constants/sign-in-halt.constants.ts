// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Text keys of the sign-in halt: the outcome of a connection test that Distill answered itself after three rejected passwords,
 * and the lines of the deliberate release of one more try.
 */
export const SIGN_IN_HALT_KEYS = {
  halted: 'connection-test.kind.sign-in-halted',
  release: 'connection-test.halt-release',
  released: 'connection-test.halt-released',
  error: 'connection-test.halt-error',
} as const;
