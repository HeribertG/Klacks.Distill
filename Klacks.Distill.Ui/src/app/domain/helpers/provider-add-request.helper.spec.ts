// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ProviderAddForm } from '../models/llm/provider-add-form.interface';
import { providerAddRequest } from './provider-add-request.helper';

const form = (overrides: Partial<ProviderAddForm> = {}): ProviderAddForm => ({
  providerId: 'my-ai',
  providerName: 'My AI',
  apiKey: '',
  requiresApiKey: true,
  baseUrl: '',
  apiVersion: '',
  isEnabled: false,
  priority: 10,
  ...overrides,
});

describe('providerAddRequest', () => {
  it('has only the required properties when nothing optional was entered', () => {
    const request = providerAddRequest(form());

    expect(request).toEqual({ providerId: 'my-ai', providerName: 'My AI', requiresApiKey: true, isEnabled: false, priority: 10 });
    expect(Object.keys(request)).not.toContain('apiKey');
    expect(Object.keys(request)).not.toContain('baseUrl');
    expect(Object.keys(request)).not.toContain('apiVersion');
  });

  it('trims the id and the name', () => {
    const request = providerAddRequest(form({ providerId: '  my-ai ', providerName: '  My AI  ' }));

    expect(request.providerId).toBe('my-ai');
    expect(request.providerName).toBe('My AI');
  });

  it('sends the key, the address and the API version trimmed when they were entered', () => {
    const request = providerAddRequest(form({ apiKey: ' sk-test ', baseUrl: ' https://api.example.org/v1/ ', apiVersion: ' 2024-06-01 ' }));

    expect(request.apiKey).toBe('sk-test');
    expect(request.baseUrl).toBe('https://api.example.org/v1/');
    expect(request.apiVersion).toBe('2024-06-01');
  });

  it('sends no key for a blank key, and none for a provider that needs no key', () => {
    expect(Object.keys(providerAddRequest(form({ apiKey: '   ' })))).not.toContain('apiKey');
    expect(Object.keys(providerAddRequest(form({ apiKey: 'sk-test', requiresApiKey: false })))).not.toContain('apiKey');
  });

  it('carries the enabled flag, requiresApiKey and the priority', () => {
    const request = providerAddRequest(form({ isEnabled: true, requiresApiKey: false, priority: 77 }));

    expect(request.isEnabled).toBe(true);
    expect(request.requiresApiKey).toBe(false);
    expect(request.priority).toBe(77);
  });

  it('switches a new provider on when a key is sent with it', () => {
    expect(providerAddRequest(form({ apiKey: 'sk-test', isEnabled: false })).isEnabled).toBe(true);
    expect(providerAddRequest(form({ apiKey: 'sk-test', requiresApiKey: false, isEnabled: false })).isEnabled).toBe(false);
  });
});
