// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** The steps of the authenticator dialog: asking for a key, scanning and confirming, the recovery codes, or a failure. */
export type TotpEnrolmentPhase = 'loading' | 'scan' | 'codes' | 'failed';