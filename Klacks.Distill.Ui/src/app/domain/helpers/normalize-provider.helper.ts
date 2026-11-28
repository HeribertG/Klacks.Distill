// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Turns a provider of the wire into the provider the page works with: an API that does not send apiVersion gives null, one
 * that does not send priority gives the default priority.
 * @param wire - The provider as the API listed it
 */
import { AiSettingsLimits } from '../constants/ai-settings-limits.constants';
import { LlmProvider } from '../models/llm/llm-provider.interface';
import { LlmProviderWire } from '../models/llm/llm-provider-wire.interface';

export function normalizeProvider(wire: LlmProviderWire): LlmProvider {
  return {
    ...wire,
    apiVersion: wire.apiVersion ?? null,
    priority: wire.priority ?? AiSettingsLimits.PRIORITY_DEFAULT,
  };
}
