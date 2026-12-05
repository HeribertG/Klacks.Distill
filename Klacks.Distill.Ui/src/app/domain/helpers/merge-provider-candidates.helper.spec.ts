// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ProviderCandidate } from '../models/llm/provider-candidate.interface';
import { mergeProviderCandidates } from './merge-provider-candidates.helper';

const candidate = (providerId: string, overrides: Partial<ProviderCandidate> = {}): ProviderCandidate => ({
  providerId,
  providerName: providerId,
  baseUrl: `https://${providerId}.example.org/v1/`,
  apiVersion: null,
  requiresApiKey: true,
  docsUrl: null,
  source: 'catalog',
  connectivity: 'Reachable',
  ...overrides,
});

describe('mergeProviderCandidates', () => {
  const ids = (list: readonly ProviderCandidate[]): string[] => list.map((item) => item.providerId);

  it('adds only candidates whose id is not listed yet and keeps the order of both lists', () => {
    const merged = mergeProviderCandidates(
      [candidate('a'), candidate('b')],
      [candidate('a'), candidate('b'), candidate('web-x', { source: 'web' }), candidate('web-y', { source: 'web' })],
    );

    expect(ids(merged)).toEqual(['a', 'b', 'web-x', 'web-y']);
  });

  it('keeps catalog candidates before web candidates, also when a new catalog candidate comes with a later answer', () => {
    const merged = mergeProviderCandidates([candidate('a'), candidate('web-x', { source: 'web' })], [candidate('c'), candidate('web-y', { source: 'web' })]);

    expect(ids(merged)).toEqual(['a', 'c', 'web-x', 'web-y']);
  });

  it('keeps the listed candidate when the new answer repeats its id, and drops a repeated id within the answer', () => {
    const listed = candidate('a', { connectivity: 'Unreachable' });
    const merged = mergeProviderCandidates([listed], [candidate('a'), candidate('web-x', { source: 'web' }), candidate('web-x', { source: 'web' })]);

    expect(merged[0]).toBe(listed);
    expect(ids(merged)).toEqual(['a', 'web-x']);
  });
});
