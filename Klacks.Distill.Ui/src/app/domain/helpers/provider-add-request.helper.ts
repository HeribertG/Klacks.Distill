// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Builds the body of the provider creation from the dialog form: id and name trimmed; apiKey, baseUrl and apiVersion exist
 * only when something was entered (the key only when the provider needs one). A key that is sent switches the provider on
 * (isEnabled true), as the server does too.
 * @param form - The entries of the dialog
 */
import { AddLlmProviderRequest } from '../models/llm/add-llm-provider-request.interface';
import { ProviderAddForm } from '../models/llm/provider-add-form.interface';

export function providerAddRequest(form: ProviderAddForm): AddLlmProviderRequest {
  const apiKey = form.apiKey.trim();
  const baseUrl = form.baseUrl.trim();
  const apiVersion = form.apiVersion.trim();
  const keySent = apiKey !== '' && form.requiresApiKey;
  return {
    providerId: form.providerId.trim(),
    providerName: form.providerName.trim(),
    ...(keySent ? { apiKey } : {}),
    requiresApiKey: form.requiresApiKey,
    ...(baseUrl !== '' ? { baseUrl } : {}),
    ...(apiVersion !== '' ? { apiVersion } : {}),
    isEnabled: form.isEnabled || keySent,
    priority: form.priority,
  };
}
