// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** The second factor typed at sign-in: the authenticator code or one recovery code. */
export type SecondFactorCode = { readonly totpCode: string } | { readonly recoveryCode: string };
