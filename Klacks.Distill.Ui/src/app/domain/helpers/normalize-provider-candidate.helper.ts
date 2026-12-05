// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Turns a candidate of the wire into the candidate the dialog works with: a missing address becomes empty text, a missing
 * version or documentation address null, a missing key flag false, a connectivity that is not one of the four known values
 * becomes Unknown, and the source becomes catalog when it is Catalog or missing (an API without web search), else web, so an
 * origin Distill does not know is marked as unverified.
 * @param wire - The candidate as the API sent it
 */
import { ProviderCandidate } from '../models/llm/provider-candidate.interface';
import { ProviderCandidateSource } from '../models/llm/provider-candidate-source.type';
import { ProviderCandidateWire } from '../models/llm/provider-candidate-wire.interface';
import { ProviderConnectivity } from '../models/llm/provider-connectivity.type';

const KNOWN_CONNECTIVITY: readonly ProviderConnectivity[] = ['Unknown', 'Reachable', 'ReachableNeedsKey', 'Unreachable'];
const UNKNOWN_CONNECTIVITY: ProviderConnectivity = 'Unknown';
const CATALOG_WIRE_SOURCE = 'Catalog';
const CATALOG_SOURCE: ProviderCandidateSource = 'catalog';
const WEB_SOURCE: ProviderCandidateSource = 'web';

const connectivityOf = (value: string | undefined): ProviderConnectivity =>
  KNOWN_CONNECTIVITY.find((known) => known === value) ?? UNKNOWN_CONNECTIVITY;

const sourceOf = (value: string | undefined): ProviderCandidateSource =>
  value === undefined || value === CATALOG_WIRE_SOURCE ? CATALOG_SOURCE : WEB_SOURCE;

export function normalizeProviderCandidate(wire: ProviderCandidateWire): ProviderCandidate {
  return {
    providerId: wire.providerId,
    providerName: wire.providerName,
    baseUrl: wire.baseUrl ?? '',
    apiVersion: wire.apiVersion ?? null,
    requiresApiKey: wire.requiresApiKey ?? false,
    docsUrl: wire.docsUrl ?? null,
    source: sourceOf(wire.source),
    connectivity: connectivityOf(wire.connectivity),
  };
}
