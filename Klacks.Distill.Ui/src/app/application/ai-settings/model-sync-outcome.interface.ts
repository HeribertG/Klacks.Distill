// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ModelSyncResult } from '../../domain/models/llm/model-sync-result.interface';

/**
 * The end of a model update for the card: the result, or the i18n key of the error text, or neither when the session ended
 * (401, the sign-in page takes over and says nothing).
 */
export interface ModelSyncOutcome {
  readonly result: ModelSyncResult | null;
  readonly errorKey: string | null;
  readonly sessionEnded: boolean;
}
