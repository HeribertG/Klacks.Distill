// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HelperNetworkState } from './helper-network-state.type';
import { LinkedDeviceNetwork } from './linked-device-network.type';

export interface LinkedDeviceSession {
  readonly accountId: string;
  readonly network: LinkedDeviceNetwork;
  readonly running: boolean;
  readonly connected: boolean;
  readonly lastServerTrafficUtc: string | null;
  readonly notified: number;
  readonly state: HelperNetworkState | null;
  readonly bannedUntilUtc: string | null;
  readonly restartsStopped: boolean;
  readonly helperVersion: string | null;
  readonly helperBuiltUtc: string | null;
}
