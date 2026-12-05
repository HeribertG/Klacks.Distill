// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ProviderCandidate } from './provider-candidate.interface';
import { WebSearchAvailability } from './web-search-availability.type';

/**
 * The answer of the provider discovery after normalizing: what became of the web search and the candidates, catalog candidates
 * first, then web candidates.
 */
export interface ProviderDiscovery {
  readonly webSearch: WebSearchAvailability;
  readonly candidates: readonly ProviderCandidate[];
}
