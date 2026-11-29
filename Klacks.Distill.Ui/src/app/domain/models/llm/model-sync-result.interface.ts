// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ModelSyncProviderResult } from './model-sync-provider-result.interface';

/**
 * The answer of POST /api/llm/models/sync: the UTC time of the update and one entry per enabled provider, in the order the
 * update went through them.
 */
export interface ModelSyncResult {
  readonly syncedAt: string;
  readonly providers: readonly ModelSyncProviderResult[];
}
