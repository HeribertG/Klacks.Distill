// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ProviderCandidate } from '../../domain/models/llm/provider-candidate.interface';
import { WebSearchAvailability } from '../../domain/models/llm/web-search-availability.type';

/**
 * The answer of the discovery for the dialog: the candidates and what became of the web search (NotAvailable when none was asked
 * for or the request failed), or the i18n key of the error text, or neither a text when the session ended (401, the sign-in page
 * takes over and says nothing).
 */
export interface ProviderDiscoveryOutcome {
  readonly candidates: readonly ProviderCandidate[];
  readonly webSearch: WebSearchAvailability;
  readonly errorKey: string | null;
  readonly sessionEnded: boolean;
}
