// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * One thing the sign-in of this session cancelled on the recovery way (F47): an announced change, a waiting passkey, or (kind SignIn) a
 * session signed in with a recovery code that was signed out; requestedUtc is when it was announced or signed in.
 */
export interface SignInCancelNotice {
  readonly kind: string;
  readonly requestedUtc: string;
  readonly effectiveUtc: string | null;
  readonly cancelledUtc: string;
}
