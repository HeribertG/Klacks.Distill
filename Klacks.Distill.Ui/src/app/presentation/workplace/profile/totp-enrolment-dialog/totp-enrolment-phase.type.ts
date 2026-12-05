// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The steps of the authenticator dialog: asking for a key, a current code of the connected app (to replace it), scanning and confirming,
 * the recovery codes, or a failure.
 */
export type TotpEnrolmentPhase = 'loading' | 'current' | 'scan' | 'codes' | 'failed';
