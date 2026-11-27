// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { LlmProvider } from '../models/llm/llm-provider.interface';
import { ProviderForm } from '../models/llm/provider-form.interface';
import { providerUpdateRequest } from './provider-update-request.helper';

const provider: LlmProvider = {
  providerId: 'deepseek',
  providerName: 'DeepSeek',
  baseUrl: 'https://api.deepseek.com/v1/',
  requiresApiKey: true,
  hasApiKey: true,
  isEnabled: true,
};

const form = (overrides: Partial<ProviderForm> = {}): ProviderForm => ({
  apiKey: '',
  clearApiKey: false,
  baseUrl: provider.baseUrl ?? '',
  isEnabled: true,
  ...overrides,
});

describe('providerUpdateRequest', () => {
  it('has no apiKey property when no key was typed', () => {
    const request = providerUpdateRequest(provider, form());

    expect(Object.keys(request)).not.toContain('apiKey');
    expect(request).toEqual({ clearApiKey: false, isEnabled: true });
  });

  it('has no apiKey property for a blank key', () => {
    expect(Object.keys(providerUpdateRequest(provider, form({ apiKey: '   ' })))).not.toContain('apiKey');
  });

  it('sends the typed key trimmed', () => {
    expect(providerUpdateRequest(provider, form({ apiKey: '  sk-test  ' })).apiKey).toBe('sk-test');
  });

  it('sends clearApiKey and never a key when "delete the stored key" is set', () => {
    const request = providerUpdateRequest(provider, form({ apiKey: 'sk-test', clearApiKey: true }));

    expect(request.clearApiKey).toBe(true);
    expect(Object.keys(request)).not.toContain('apiKey');
  });

  it('omits an unchanged address and sends a changed one trimmed', () => {
    expect(Object.keys(providerUpdateRequest(provider, form()))).not.toContain('baseUrl');
    expect(Object.keys(providerUpdateRequest(provider, form({ baseUrl: '  ' })))).not.toContain('baseUrl');
    expect(providerUpdateRequest(provider, form({ baseUrl: ' https://proxy.example.org/v1/ ' })).baseUrl).toBe(
      'https://proxy.example.org/v1/',
    );
  });

  it('sends an address for a provider that has none stored', () => {
    expect(providerUpdateRequest({ ...provider, baseUrl: null }, form({ baseUrl: 'https://x.example.org/' })).baseUrl).toBe(
      'https://x.example.org/',
    );
  });

  it('carries the enabled flag', () => {
    expect(providerUpdateRequest(provider, form({ isEnabled: false })).isEnabled).toBe(false);
  });
});
