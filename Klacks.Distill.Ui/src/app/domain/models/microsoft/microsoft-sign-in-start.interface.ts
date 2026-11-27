// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface MicrosoftSignInStart {
  readonly signInId: string;
  readonly userCode: string;
  readonly verificationUri: string;
  readonly expiresUtc: string;
  readonly intervalSeconds: number;
}
