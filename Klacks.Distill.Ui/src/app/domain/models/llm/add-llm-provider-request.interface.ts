// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Body of POST /api/llm/providers. apiKey, baseUrl and apiVersion are present only when something was entered. The key is
 * the text typed into the write-only key field; it goes to the server and is never stored on the page.
 */
export interface AddLlmProviderRequest {
  readonly providerId: string;
  readonly providerName: string;
  readonly apiKey?: string;
  readonly requiresApiKey: boolean;
  readonly baseUrl?: string;
  readonly apiVersion?: string;
  readonly isEnabled: boolean;
  readonly priority: number;
}
