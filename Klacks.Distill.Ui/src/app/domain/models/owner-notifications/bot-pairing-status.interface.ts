// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { BotPairingStateName } from './bot-pairing-state.type';

export interface BotPairingStatus {
  readonly state: BotPairingStateName;
  readonly receivedUtc: string | null;
  readonly chatIdEnding: string | null;
}
