// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ProviderCandidateWire } from './provider-candidate-wire.interface';

/**
 * The answer of POST /api/llm/providers/discover. webSearch says what became of the web search (NotAvailable when none was asked
 * for); candidates may be missing; webSearchTokensCharged is only sent when a search was asked for and is not read.
 * normalizeProviderDiscovery turns it into a ProviderDiscovery.
 */
export interface ProviderDiscoveryWire {
  readonly webSearch?: string;
  readonly candidates?: readonly ProviderCandidateWire[];
  readonly webSearchTokensCharged?: number;
}
