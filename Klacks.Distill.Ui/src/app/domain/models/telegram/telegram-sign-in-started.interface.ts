// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface TelegramSignInStarted {
  readonly signInId: string;
  readonly codeDelivery: string;
  readonly expiresUtc: string;
}
