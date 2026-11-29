// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ProviderCandidateWire } from '../models/llm/provider-candidate-wire.interface';
import { normalizeProviderCandidate } from './normalize-provider-candidate.helper';

const wire = (overrides: Partial<ProviderCandidateWire> = {}): ProviderCandidateWire => ({
  providerId: 'groq',
  providerName: 'Groq',
  baseUrl: 'https://api.groq.com/openai/v1/',
  apiVersion: null,
  requiresApiKey: true,
  docsUrl: 'https://console.groq.com/docs',
  source: 'Catalog',
  connectivity: 'Reachable',
  ...overrides,
});

describe('normalizeProviderCandidate', () => {
  it('keeps the fields of a complete candidate and drops the source', () => {
    expect(normalizeProviderCandidate(wire({ apiVersion: '2023-06-01' }))).toEqual({
      providerId: 'groq',
      providerName: 'Groq',
      baseUrl: 'https://api.groq.com/openai/v1/',
      apiVersion: '2023-06-01',
      requiresApiKey: true,
      docsUrl: 'https://console.groq.com/docs',
      connectivity: 'Reachable',
    });
  });

  it.each(['Unknown', 'Reachable', 'ReachableNeedsKey', 'Unreachable'] as const)('keeps the connectivity %s', (connectivity) => {
    expect(normalizeProviderCandidate(wire({ connectivity })).connectivity).toBe(connectivity);
  });

  it('turns a missing or unknown connectivity into Unknown', () => {
    expect(normalizeProviderCandidate(wire({ connectivity: undefined })).connectivity).toBe('Unknown');
    expect(normalizeProviderCandidate(wire({ connectivity: 'Sleeping' })).connectivity).toBe('Unknown');
  });

  it('fills a missing address, version, documentation address and key flag', () => {
    expect(normalizeProviderCandidate({ providerId: 'x', providerName: 'X' })).toEqual({
      providerId: 'x',
      providerName: 'X',
      baseUrl: '',
      apiVersion: null,
      requiresApiKey: false,
      docsUrl: null,
      connectivity: 'Unknown',
    });
  });
});
