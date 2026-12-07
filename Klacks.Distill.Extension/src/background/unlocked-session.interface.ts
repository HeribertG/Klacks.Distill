// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface UnlockedSession {
  vaultId: string;
  keyVersion: number;
  rawKeyB64: string;
}
