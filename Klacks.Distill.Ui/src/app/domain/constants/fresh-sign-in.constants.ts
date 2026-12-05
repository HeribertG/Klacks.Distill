// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The mark of a 403 that asks for a fresh sign-in (the API's FreshSignInRequirement): only this header tells it from every other 403.
 */
export const FRESH_SIGN_IN_HEADER = 'X-Distill-Fresh-Sign-In';
export const FRESH_SIGN_IN_REQUIRED = 'required';
