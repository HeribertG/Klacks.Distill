// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Adds the candidates of a later discovery answer to the list the dialog shows: a candidate whose id is listed already is left
 * out (the answer of a web search repeats the catalog candidates), the order of both lists is kept, and catalog candidates stay
 * before web candidates.
 * @param current - The candidates the dialog shows
 * @param incoming - The candidates of the new answer
 */
import { ProviderCandidate } from '../models/llm/provider-candidate.interface';
import { ProviderCandidateSource } from '../models/llm/provider-candidate-source.type';

const CATALOG_SOURCE: ProviderCandidateSource = 'catalog';

export function mergeProviderCandidates(
  current: readonly ProviderCandidate[],
  incoming: readonly ProviderCandidate[],
): readonly ProviderCandidate[] {
  const known = new Set(current.map((candidate) => candidate.providerId));
  const added = incoming.filter((candidate) => {
    if (known.has(candidate.providerId)) return false;
    known.add(candidate.providerId);
    return true;
  });
  const all = [...current, ...added];
  return [...all.filter((candidate) => candidate.source === CATALOG_SOURCE), ...all.filter((candidate) => candidate.source !== CATALOG_SOURCE)];
}
