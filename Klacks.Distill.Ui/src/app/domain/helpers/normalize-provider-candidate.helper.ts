// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Turns a candidate of the wire into the candidate the dialog works with: a missing address becomes empty text, a missing
 * version or documentation address null, a missing key flag false, and a connectivity that is not one of the four known
 * values becomes Unknown.
 * @param wire - The candidate as the API sent it
 */
import { ProviderCandidate } from '../models/llm/provider-candidate.interface';
import { ProviderCandidateWire } from '../models/llm/provider-candidate-wire.interface';
import { ProviderConnectivity } from '../models/llm/provider-connectivity.type';

const KNOWN_CONNECTIVITY: readonly ProviderConnectivity[] = ['Unknown', 'Reachable', 'ReachableNeedsKey', 'Unreachable'];
const UNKNOWN_CONNECTIVITY: ProviderConnectivity = 'Unknown';

const connectivityOf = (value: string | undefined): ProviderConnectivity =>
  KNOWN_CONNECTIVITY.find((known) => known === value) ?? UNKNOWN_CONNECTIVITY;

export function normalizeProviderCandidate(wire: ProviderCandidateWire): ProviderCandidate {
  return {
    providerId: wire.providerId,
    providerName: wire.providerName,
    baseUrl: wire.baseUrl ?? '',
    apiVersion: wire.apiVersion ?? null,
    requiresApiKey: wire.requiresApiKey ?? false,
    docsUrl: wire.docsUrl ?? null,
    connectivity: connectivityOf(wire.connectivity),
  };
}
