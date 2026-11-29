// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ProviderCandidateWire } from './provider-candidate-wire.interface';

/**
 * The answer of POST /api/llm/providers/discover. webSearch is not read (the API has no web search); candidates may be
 * missing.
 */
export interface ProviderDiscoveryWire {
  readonly webSearch?: string;
  readonly candidates?: readonly ProviderCandidateWire[];
}
