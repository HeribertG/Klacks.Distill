// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * One paired browser as the settings list shows it: never its token, only its name and when it was paired, last used and disconnected.
 * @param id - The id of the browser
 * @param name - The name the extension gave at pairing
 * @param createdUtc - When the extension was paired (UTC)
 * @param lastUsedUtc - When it last asked for the vault (UTC); null when never
 * @param revokedUtc - When the owner disconnected it (UTC); null while it is active
 */
export interface VaultDeviceSummary {
  readonly id: string;
  readonly name: string;
  readonly createdUtc: string;
  readonly lastUsedUtc: string | null;
  readonly revokedUtc: string | null;
}
