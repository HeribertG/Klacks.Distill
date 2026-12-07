// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What the add and the edit dialog of a provider close with after a successful save: the id of the provider whose key was saved
 * with it (the card then fetches and tests that provider's models at once), or null when no key was saved.
 */
export interface ProviderDialogClose {
  readonly keySavedFor: string | null;
}
