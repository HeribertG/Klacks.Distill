// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** The two steps of the sign-in page: the password, then (when needed) the authenticator or recovery code. */
export type LoginPhase = 'password' | 'code';