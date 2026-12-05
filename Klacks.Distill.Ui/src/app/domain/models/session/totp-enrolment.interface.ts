// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A waiting authenticator set-up as the API answers it once: the Base32 key to type by hand, the otpauth address the QR code
 * carries, its end and, for the first setup only, the id the setup must name. The key is a secret: never logged or stored.
 */
export interface TotpEnrolment {
  readonly secret: string;
  readonly otpAuthUri: string;
  readonly expiresUtc: string;
  readonly enrolmentId: string | null;
}
