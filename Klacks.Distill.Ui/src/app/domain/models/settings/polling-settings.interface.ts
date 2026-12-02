// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface PollingSettings {
  readonly autoPollingEnabled: boolean;
  readonly pollIntervalMinutes: number;
  readonly disabledByServer: boolean;
}
