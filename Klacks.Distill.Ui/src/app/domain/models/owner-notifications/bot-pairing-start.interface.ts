// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface BotPairingStart {
  readonly deepLink: string;
  readonly expiresUtc: string;
}
