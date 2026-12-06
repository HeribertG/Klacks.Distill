// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The steps of the first setup: confirming the server with the setup code (internet mode, only without a valid setup link), the
 * password, the authenticator (internet mode), the recovery codes (internet mode) and the first passkey (internet mode, when the
 * browser supports it; can be skipped).
 */
export type SetupPhase = 'server' | 'password' | 'authenticator' | 'codes' | 'passkey';