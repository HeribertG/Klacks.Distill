// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What the provider dialog hands to the page service on save. apiKey is the text typed into the write-only key field
 * (empty = keep the stored key); the dialog empties its own copy before the request starts. providerName, apiVersion and
 * priority are the entries as typed, checked by the dialog before.
 */
export interface ProviderForm {
  readonly providerName: string;
  readonly apiKey: string;
  readonly clearApiKey: boolean;
  readonly requiresApiKey: boolean;
  readonly baseUrl: string;
  readonly apiVersion: string;
  readonly priority: number;
  readonly isEnabled: boolean;
}
