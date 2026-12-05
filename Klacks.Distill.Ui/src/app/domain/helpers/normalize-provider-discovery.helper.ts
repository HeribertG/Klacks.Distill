// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Turns the answer of the provider discovery into a ProviderDiscovery: a missing answer or missing candidates give an empty list,
 * a missing web search state NotAvailable, and a state Distill does not know Failed (the search did not give a usable result).
 * @param answer - The answer as the API sent it; null for an empty body
 */
import { ProviderDiscovery } from '../models/llm/provider-discovery.interface';
import { ProviderDiscoveryWire } from '../models/llm/provider-discovery-wire.interface';
import { WebSearchAvailability } from '../models/llm/web-search-availability.type';
import { normalizeProviderCandidate } from './normalize-provider-candidate.helper';

const KNOWN_AVAILABILITY: readonly WebSearchAvailability[] = ['NotAvailable', 'Done', 'SkippedBudget', 'NotConfigured', 'Failed'];
const MISSING_AVAILABILITY: WebSearchAvailability = 'NotAvailable';
const UNKNOWN_AVAILABILITY: WebSearchAvailability = 'Failed';

const availabilityOf = (value: string | undefined): WebSearchAvailability =>
  value === undefined ? MISSING_AVAILABILITY : (KNOWN_AVAILABILITY.find((known) => known === value) ?? UNKNOWN_AVAILABILITY);

export function normalizeProviderDiscovery(answer: ProviderDiscoveryWire | null): ProviderDiscovery {
  return {
    webSearch: availabilityOf(answer?.webSearch),
    candidates: (answer?.candidates ?? []).map(normalizeProviderCandidate),
  };
}
