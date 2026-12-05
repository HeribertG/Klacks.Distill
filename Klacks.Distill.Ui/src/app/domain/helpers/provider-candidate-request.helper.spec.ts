// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ProviderCandidate } from '../models/llm/provider-candidate.interface';
import { providerCandidateRequest } from './provider-candidate-request.helper';

const candidate = (overrides: Partial<ProviderCandidate> = {}): ProviderCandidate => ({
  providerId: 'groq',
  providerName: 'Groq',
  baseUrl: 'https://api.groq.com/openai/v1/',
  apiVersion: null,
  requiresApiKey: true,
  docsUrl: 'https://console.groq.com/docs',
  source: 'catalog',
  connectivity: 'Reachable',
  ...overrides,
});

describe('providerCandidateRequest', () => {
  it('takes the fields of the candidate as they are, switched off, with priority 10 and without a key', () => {
    const request = providerCandidateRequest(candidate());

    expect(request).toEqual({
      providerId: 'groq',
      providerName: 'Groq',
      requiresApiKey: true,
      baseUrl: 'https://api.groq.com/openai/v1/',
      isEnabled: false,
      priority: 10,
    });
    expect(Object.keys(request)).not.toContain('apiKey');
    expect(Object.keys(request)).not.toContain('apiVersion');
    expect(Object.keys(request)).not.toContain('docsUrl');
  });

  it('sends the API version of the candidate when it has one', () => {
    expect(providerCandidateRequest(candidate({ apiVersion: '2023-06-01' })).apiVersion).toBe('2023-06-01');
  });

  it('keeps a candidate that needs no key as one that needs none', () => {
    expect(providerCandidateRequest(candidate({ requiresApiKey: false })).requiresApiKey).toBe(false);
  });
});
