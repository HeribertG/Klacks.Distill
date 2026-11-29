// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ModelSyncProviderResult } from './model-sync-provider-result.interface';

/**
 * One provider of a model update as the result dialog shows it: the result of the provider (the three counts that are never
 * added together, the value of "skipped" and whether the list was incomplete) with its name (the id when the provider is no
 * longer listed).
 */
export interface ModelSyncLine extends ModelSyncProviderResult {
  readonly providerName: string;
}
