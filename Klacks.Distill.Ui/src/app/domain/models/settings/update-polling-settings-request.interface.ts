// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Body of PUT /api/settings/polling: both values are required. pollIntervalMinutes is a whole number from 5 to 1440.
 */
export interface UpdatePollingSettingsRequest {
  readonly autoPollingEnabled: boolean;
  readonly pollIntervalMinutes: number;
}
