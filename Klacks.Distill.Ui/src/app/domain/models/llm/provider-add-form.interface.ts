// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What the "add provider" dialog hands to the page service on save, with the entries as typed (the request helper trims
 * them). apiKey is the text of the write-only key field; the dialog empties its own copy before the request starts.
 */
export interface ProviderAddForm {
  readonly providerId: string;
  readonly providerName: string;
  readonly apiKey: string;
  readonly requiresApiKey: boolean;
  readonly baseUrl: string;
  readonly apiVersion: string;
  readonly isEnabled: boolean;
  readonly priority: number;
}
