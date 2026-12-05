// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The mark of a 403 that asks for a fresh sign-in (the API's FreshSignInRequirement): only this header tells it from every other 403.
 * FRESH_PASSKEY_REQUIRED asks for a confirmation by passkey only (lifting the locks of the sign-in brake).
 */
export const FRESH_SIGN_IN_HEADER = 'X-Distill-Fresh-Sign-In';
export const FRESH_SIGN_IN_REQUIRED = 'required';
export const FRESH_PASSKEY_REQUIRED = 'passkey';
