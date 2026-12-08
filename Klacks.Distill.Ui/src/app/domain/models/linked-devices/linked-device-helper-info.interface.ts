// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HelperUnavailableReason } from './helper-unavailable-reason.type';
import { LinkedDeviceNetwork } from './linked-device-network.type';

export interface LinkedDeviceHelperInfo {
  readonly network: LinkedDeviceNetwork;
  readonly available: boolean;
  readonly reason: HelperUnavailableReason | null;
  readonly helperVersion: string | null;
  readonly builtUtc: string | null;
  readonly ageDays: number | null;
  readonly ageWarning: boolean;
  readonly installable: boolean;
  readonly updateAvailable: boolean;
}
