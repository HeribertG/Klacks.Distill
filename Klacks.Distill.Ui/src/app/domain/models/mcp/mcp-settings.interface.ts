// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The state of the access for external AI tools as the API reports it.
 * @param enabled - The main switch; off by default
 * @param allowedByConfiguration - False when the installation's configuration forbids the access for good
 * @param internetMode - True when the installation runs in the internet mode, where the access follows later with its own sign-in
 */
export interface McpSettings {
  readonly enabled: boolean;
  readonly allowedByConfiguration: boolean;
  readonly internetMode: boolean;
}
