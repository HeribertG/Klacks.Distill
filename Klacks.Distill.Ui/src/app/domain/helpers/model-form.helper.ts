// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Checks of the "add model" form against the rules of the API. The id in Distill is a path segment of later requests, so
 * it must not contain a slash and must not consist only of dots; the name at the provider may contain a slash.
 * @param request - The entries of the form, already trimmed
 * @param apiModelId - The model name at the provider, from which an id in Distill is proposed
 */
import { AiSettingsLimits, MODEL_ID_PATTERN, MODEL_ID_SLASH_REPLACEMENT } from '../constants/ai-settings-limits.constants';
import { AddLlmModelRequest } from '../models/llm/add-llm-model-request.interface';

export const MODEL_REQUIRED_KEY = 'ai-settings.model.error.required';
export const MODEL_ID_INVALID_KEY = 'ai-settings.model.error.id-invalid';
export const MODEL_TOO_LONG_KEY = 'ai-settings.model.error.too-long';

export function suggestModelId(apiModelId: string): string {
  return apiModelId.trim().replaceAll('/', MODEL_ID_SLASH_REPLACEMENT);
}

export function modelFormErrorKey(request: AddLlmModelRequest): string | null {
  const entries = [request.modelId, request.modelName, request.apiModelId, request.providerId];
  if (entries.some((entry) => entry.trim() === '')) {
    return MODEL_REQUIRED_KEY;
  }
  if (!MODEL_ID_PATTERN.test(request.modelId)) {
    return MODEL_ID_INVALID_KEY;
  }
  if (
    request.modelId.length > AiSettingsLimits.MODEL_ID_MAX_LENGTH ||
    request.apiModelId.length > AiSettingsLimits.API_MODEL_ID_MAX_LENGTH ||
    request.modelName.length > AiSettingsLimits.MODEL_NAME_MAX_LENGTH
  ) {
    return MODEL_TOO_LONG_KEY;
  }
  return null;
}
