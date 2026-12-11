// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What one model update did for one provider, as POST /api/llm/models/sync lists it. newModelsCount are models stored switched
 * on (or switched on again), failedModelsCount are models stored switched off because their test failed, deactivatedModelsCount
 * are models switched off because the provider no longer lists them. skipped is a text of the API (NoKey, BudgetExhausted,
 * ProviderError, Unreachable, TestLimitReached, ChangedDuringSync, KeyRejected, DestinationNotApproved, or a value a later version adds) or null; listIncomplete
 * says that the list had more pages, so nothing was switched off.
 */
export interface ModelSyncProviderResult {
  readonly providerId: string;
  readonly newModelsCount: number;
  readonly failedModelsCount: number;
  readonly deactivatedModelsCount: number;
  readonly skipped: string | null;
  readonly listIncomplete: boolean;
}
