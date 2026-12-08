// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The state of the built-in Microsoft sign-in as the API reports it.
 * @param ready - True when a usable application id applies at the moment (the own one, else the one of the installation)
 * @param ownClientId - The application id the owner entered under "Erweitert"; null when the standard applies
 */
export interface MicrosoftSignInSettings {
  readonly ready: boolean;
  readonly ownClientId: string | null;
}
