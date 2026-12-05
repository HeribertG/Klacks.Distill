// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The body of POST /api/llm/providers/discover when the owner asks for the web search; the plain catalog call sends no body.
 */
export interface ProviderDiscoverRequest {
  readonly webSearch: true;
}
