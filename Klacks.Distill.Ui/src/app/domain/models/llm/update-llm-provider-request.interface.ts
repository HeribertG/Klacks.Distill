// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Body of PUT /api/llm/providers/{id}. apiKey is present only when a new key was typed (absent = keep the stored key),
 * baseUrl only when the address was changed (absent = keep it), providerName only when it was changed and is not blank, apiVersion
 * only when it was changed (an empty text clears the stored version, absent = keep it). The server drops the stored key when
 * the new address names another scheme, host or port, unless a key is sent with it, and deletes the stored key when
 * requiresApiKey is false. requiresApiKey and priority are always sent.
 */
export interface UpdateLlmProviderRequest {
  readonly providerName?: string;
  readonly apiKey?: string;
  readonly clearApiKey: boolean;
  readonly requiresApiKey: boolean;
  readonly baseUrl?: string;
  readonly apiVersion?: string;
  readonly priority: number;
  readonly isEnabled: boolean;
}
