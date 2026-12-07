// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { LlmProvider } from '../models/llm/llm-provider.interface';
import { ProviderForm } from '../models/llm/provider-form.interface';
import { providerUpdateRequest } from './provider-update-request.helper';

const provider: LlmProvider = {
  providerId: 'deepseek',
  providerName: 'DeepSeek',
  baseUrl: 'https://api.deepseek.com/v1/',
  apiVersion: null,
  priority: 10,
  requiresApiKey: true,
  hasApiKey: true,
  isEnabled: true,
};

const form = (overrides: Partial<ProviderForm> = {}): ProviderForm => ({
  providerName: provider.providerName,
  apiKey: '',
  clearApiKey: false,
  requiresApiKey: true,
  baseUrl: provider.baseUrl ?? '',
  apiVersion: '',
  priority: 10,
  isEnabled: true,
  ...overrides,
});

describe('providerUpdateRequest', () => {
  it('has no apiKey property when no key was typed', () => {
    const request = providerUpdateRequest(provider, form());

    expect(Object.keys(request)).not.toContain('apiKey');
    expect(request).toEqual({ clearApiKey: false, requiresApiKey: true, priority: 10, isEnabled: true });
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

  it('never sends a key, typed or not, and clearApiKey false, when the provider does not require a key', () => {
    const typed = providerUpdateRequest(provider, form({ requiresApiKey: false, apiKey: 'sk-test' }));
    const cleared = providerUpdateRequest(provider, form({ requiresApiKey: false, apiKey: 'sk-test', clearApiKey: true }));

    expect(Object.keys(typed)).not.toContain('apiKey');
    expect(typed.clearApiKey).toBe(false);
    expect(Object.keys(cleared)).not.toContain('apiKey');
    expect(cleared.clearApiKey).toBe(false);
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

  it('always sends requiresApiKey and the priority', () => {
    const request = providerUpdateRequest(provider, form({ requiresApiKey: false, priority: 42 }));

    expect(request.requiresApiKey).toBe(false);
    expect(request.priority).toBe(42);
  });

  it('sends the name only when it was changed, trimmed, and never a blank one', () => {
    expect(Object.keys(providerUpdateRequest(provider, form()))).not.toContain('providerName');
    expect(Object.keys(providerUpdateRequest(provider, form({ providerName: '   ' })))).not.toContain('providerName');
    expect(providerUpdateRequest(provider, form({ providerName: ' DeepSeek EU ' })).providerName).toBe('DeepSeek EU');
  });

  it('sends the API version only when it was changed: left unchanged = omitted, a changed value = the value', () => {
    const versioned = { ...provider, apiVersion: '2024-06-01' };

    expect(Object.keys(providerUpdateRequest(provider, form()))).not.toContain('apiVersion');
    expect(Object.keys(providerUpdateRequest(provider, form({ apiVersion: '  ' })))).not.toContain('apiVersion');
    expect(Object.keys(providerUpdateRequest(versioned, form({ apiVersion: '2024-06-01' })))).not.toContain('apiVersion');
    expect(Object.keys(providerUpdateRequest(versioned, form({ apiVersion: ' 2024-06-01 ' })))).not.toContain('apiVersion');
    expect(providerUpdateRequest(provider, form({ apiVersion: ' 2025-01-01 ' })).apiVersion).toBe('2025-01-01');
    expect(providerUpdateRequest(versioned, form({ apiVersion: '2025-01-01' })).apiVersion).toBe('2025-01-01');
  });

  it('sends an emptied stored API version as the empty text, which clears it', () => {
    const versioned = { ...provider, apiVersion: '2024-06-01' };

    expect(providerUpdateRequest(versioned, form({ apiVersion: '' })).apiVersion).toBe('');
    expect(providerUpdateRequest(versioned, form({ apiVersion: '   ' })).apiVersion).toBe('');
  });

  it('switches the provider on when a key is sent, also when the switch was off, and keeps the switch otherwise', () => {
    expect(providerUpdateRequest(provider, form({ apiKey: 'sk-test', isEnabled: false })).isEnabled).toBe(true);
    expect(providerUpdateRequest(provider, form({ apiKey: '', isEnabled: false })).isEnabled).toBe(false);
    expect(providerUpdateRequest(provider, form({ apiKey: 'sk-test', clearApiKey: true, isEnabled: false })).isEnabled).toBe(false);
    expect(providerUpdateRequest(provider, form({ apiKey: 'sk-test', requiresApiKey: false, isEnabled: false })).isEnabled).toBe(false);
  });
});
