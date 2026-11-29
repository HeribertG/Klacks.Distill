// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Builds the body of the creation of a discovered provider with the fields of the candidate as they are: switched off, with
 * the default priority and without a key (a candidate has none; the owner enters it later).
 * @param candidate - The candidate the owner chose
 */
import { AiSettingsLimits } from '../constants/ai-settings-limits.constants';
import { AddLlmProviderRequest } from '../models/llm/add-llm-provider-request.interface';
import { ProviderCandidate } from '../models/llm/provider-candidate.interface';
import { providerAddRequest } from './provider-add-request.helper';

export function providerCandidateRequest(candidate: ProviderCandidate): AddLlmProviderRequest {
  return providerAddRequest({
    providerId: candidate.providerId,
    providerName: candidate.providerName,
    apiKey: '',
    requiresApiKey: candidate.requiresApiKey,
    baseUrl: candidate.baseUrl,
    apiVersion: candidate.apiVersion ?? '',
    isEnabled: false,
    priority: AiSettingsLimits.PRIORITY_DEFAULT,
  });
}
