// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What the provider dialog hands to the page service on save. apiKey is the text typed into the write-only key field
 * (empty = keep the stored key); the dialog empties its own copy before the request starts.
 */
export interface ProviderForm {
  readonly apiKey: string;
  readonly clearApiKey: boolean;
  readonly baseUrl: string;
  readonly isEnabled: boolean;
}
