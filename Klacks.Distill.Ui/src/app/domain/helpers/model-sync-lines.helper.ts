// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Turns the answer of a model update into what the result dialog shows: one line per provider, with the provider's name from the
 * list of providers (the id when it is not in the list), and the totals of the three counts over all providers. The three
 * counts stay apart: a model that failed its test is stored switched off and is not counted as new.
 * switchedOffWithKeyNames names the providers that hold a key but are switched off, the same way.
 * @param result - The answer of the model update
 * @param providers - The providers of the page, to name the lines
 */
import { LlmProvider } from '../models/llm/llm-provider.interface';
import { ModelSyncLine } from '../models/llm/model-sync-line.interface';
import { ModelSyncResult } from '../models/llm/model-sync-result.interface';
import { ModelSyncTotals } from '../models/llm/model-sync-totals.interface';

export function modelSyncLines(result: ModelSyncResult, providers: readonly LlmProvider[]): readonly ModelSyncLine[] {
  return result.providers.map((provider) => ({
    ...provider,
    providerName: providers.find((candidate) => candidate.providerId === provider.providerId)?.providerName ?? provider.providerId,
  }));
}

export function switchedOffWithKeyNames(result: ModelSyncResult, providers: readonly LlmProvider[]): readonly string[] {
  return (result.switchedOffProvidersWithKey ?? []).map(
    (providerId) => providers.find((candidate) => candidate.providerId === providerId)?.providerName ?? providerId,
  );
}

export function modelSyncTotals(result: ModelSyncResult): ModelSyncTotals {
  return result.providers.reduce<ModelSyncTotals>(
    (sum, provider) => ({
      newModels: sum.newModels + provider.newModelsCount,
      failedModels: sum.failedModels + provider.failedModelsCount,
      deactivatedModels: sum.deactivatedModels + provider.deactivatedModelsCount,
    }),
    { newModels: 0, failedModels: 0, deactivatedModels: 0 },
  );
}
