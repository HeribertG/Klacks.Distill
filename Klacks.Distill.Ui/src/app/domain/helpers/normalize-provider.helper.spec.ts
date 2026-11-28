// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { LlmProviderWire } from '../models/llm/llm-provider-wire.interface';
import { normalizeProvider } from './normalize-provider.helper';

const wire: LlmProviderWire = {
  providerId: 'deepseek',
  providerName: 'DeepSeek',
  baseUrl: null,
  requiresApiKey: true,
  hasApiKey: false,
  isEnabled: true,
};

describe('normalizeProvider', () => {
  it('gives no API version and the default priority to a provider of an older API', () => {
    const provider = normalizeProvider(wire);

    expect(provider.apiVersion).toBeNull();
    expect(provider.priority).toBe(10);
  });

  it('keeps the values the API sent, also a priority of 0', () => {
    expect(normalizeProvider({ ...wire, apiVersion: '2024-06-01', priority: 3 })).toMatchObject({ apiVersion: '2024-06-01', priority: 3 });
    expect(normalizeProvider({ ...wire, priority: 0 }).priority).toBe(0);
  });
});
