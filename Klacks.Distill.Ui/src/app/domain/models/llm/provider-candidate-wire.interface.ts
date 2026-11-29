// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A candidate as POST /api/llm/providers/discover sends it. Every field may be missing or null in an answer of another
 * version, and connectivity is a text of the API; normalizeProviderCandidate turns it into a ProviderCandidate.
 */
export interface ProviderCandidateWire {
  readonly providerId: string;
  readonly providerName: string;
  readonly baseUrl?: string | null;
  readonly apiVersion?: string | null;
  readonly requiresApiKey?: boolean;
  readonly docsUrl?: string | null;
  readonly source?: string;
  readonly connectivity?: string;
}
