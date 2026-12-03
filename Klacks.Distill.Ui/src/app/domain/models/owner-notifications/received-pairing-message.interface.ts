// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface ReceivedPairingMessage {
  readonly receivedUtc: string | null;
  readonly chatIdEnding: string | null;
}
