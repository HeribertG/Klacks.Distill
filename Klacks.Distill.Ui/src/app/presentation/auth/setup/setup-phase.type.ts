// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The steps of the first setup: confirming the server with the setup code (internet mode, only without a valid setup link), the
 * password, the choice of the second way in (internet mode: passkey or authenticator app), the passkey or the authenticator, and the
 * recovery codes (internet mode).
 */
export type SetupPhase = 'server' | 'password' | 'choice' | 'passkey' | 'authenticator' | 'codes';
