// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The steps of the first setup: the password (and setup code), the authenticator (internet mode), the recovery codes (internet mode)
 * and the first passkey (internet mode, when the browser supports it; can be skipped).
 */
export type SetupPhase = 'password' | 'authenticator' | 'codes' | 'passkey';