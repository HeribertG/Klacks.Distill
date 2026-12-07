// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Builds the body of the provider update from the dialog form. The apiKey property exists only when a key was typed,
 * "delete the stored key" is off and the provider requires a key (a provider that does not require one never gets a key
 * sent, and clearApiKey is then sent as false); the address, the name and the API version are sent only when they differ from the stored
 * ones: a blank address or name is never sent (the server keeps the stored one), but a blank API version is sent as "" when a
 * version is stored, which clears it (left out = keep); requiresApiKey and priority are always sent. The server deletes the stored key
 * when requiresApiKey is false. A key that is sent switches the provider on (isEnabled true), as the server does too.
 * @param provider - The provider as the API listed it
 * @param form - The entries of the dialog
 */
import { LlmProvider } from '../models/llm/llm-provider.interface';
import { ProviderForm } from '../models/llm/provider-form.interface';
import { UpdateLlmProviderRequest } from '../models/llm/update-llm-provider-request.interface';

export function providerUpdateRequest(provider: LlmProvider, form: ProviderForm): UpdateLlmProviderRequest {
  const apiKey = form.apiKey.trim();
  const baseUrl = form.baseUrl.trim();
  const providerName = form.providerName.trim();
  const apiVersion = form.apiVersion.trim();
  const keySent = form.requiresApiKey && apiKey !== '' && !form.clearApiKey;
  return {
    ...(providerName !== '' && providerName !== provider.providerName ? { providerName } : {}),
    ...(keySent ? { apiKey } : {}),
    clearApiKey: form.requiresApiKey && form.clearApiKey,
    requiresApiKey: form.requiresApiKey,
    ...(baseUrl !== '' && baseUrl !== (provider.baseUrl ?? '') ? { baseUrl } : {}),
    ...(apiVersion !== (provider.apiVersion ?? '') ? { apiVersion } : {}),
    priority: form.priority,
    isEnabled: form.isEnabled || keySent,
  };
}
