// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** The two kinds of second-factor code: the authenticator code and a recovery code. */
export type CodeInputKind = 'totp' | 'recovery';