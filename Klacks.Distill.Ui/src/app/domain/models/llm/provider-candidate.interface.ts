// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ProviderConnectivity } from './provider-connectivity.type';

/**
 * A known provider that is not stored yet, as POST /api/llm/providers/discover offers it. Its fields can be sent to the add
 * request as they are. A candidate has no key. docsUrl is only a link target and is shown only when it is an https address.
 */
export interface ProviderCandidate {
  readonly providerId: string;
  readonly providerName: string;
  readonly baseUrl: string;
  readonly apiVersion: string | null;
  readonly requiresApiKey: boolean;
  readonly docsUrl: string | null;
  readonly connectivity: ProviderConnectivity;
}
