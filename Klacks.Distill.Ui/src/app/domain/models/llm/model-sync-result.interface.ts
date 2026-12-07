// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ModelSyncProviderResult } from './model-sync-provider-result.interface';

/**
 * The answer of POST /api/llm/models/sync (every enabled provider) and of POST /api/llm/providers/{id}/models/sync (that one
 * provider): the UTC time of the update and one entry per provider it asked, in the order the update went through them.
 * defaultModelName is the name of the model the update made the default because none was set (null or absent: it set none);
 * switchedOffProvidersWithKey are the ids of the providers that hold a key but are switched off, so the update did not ask them.
 */
export interface ModelSyncResult {
  readonly syncedAt: string;
  readonly providers: readonly ModelSyncProviderResult[];
  readonly defaultModelName?: string | null;
  readonly switchedOffProvidersWithKey?: readonly string[];
}
