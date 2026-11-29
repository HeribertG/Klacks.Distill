// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { providerOf } from '../../testing/ai-settings.testing';
import { ModelSyncProviderResult } from '../models/llm/model-sync-provider-result.interface';
import { modelSyncLines, modelSyncTotals } from './model-sync-lines.helper';

const lineOf = (overrides: Partial<ModelSyncProviderResult> = {}): ModelSyncProviderResult => ({
  providerId: 'deepseek',
  newModelsCount: 0,
  failedModelsCount: 0,
  deactivatedModelsCount: 0,
  skipped: null,
  listIncomplete: false,
  ...overrides,
});

describe('modelSyncLines', () => {
  it('names each line from the list of providers and keeps every other field and the order', () => {
    const lines = modelSyncLines(
      { syncedAt: 'x', providers: [lineOf({ providerId: 'groq', newModelsCount: 2, skipped: 'NoKey', listIncomplete: true }), lineOf()] },
      [providerOf(), providerOf({ providerId: 'groq', providerName: 'Groq' })],
    );

    expect(lines).toEqual([
      { providerId: 'groq', providerName: 'Groq', newModelsCount: 2, failedModelsCount: 0, deactivatedModelsCount: 0, skipped: 'NoKey', listIncomplete: true },
      { providerId: 'deepseek', providerName: 'DeepSeek', newModelsCount: 0, failedModelsCount: 0, deactivatedModelsCount: 0, skipped: null, listIncomplete: false },
    ]);
  });

  it('falls back to the id when the provider is not in the list', () => {
    expect(modelSyncLines({ syncedAt: 'x', providers: [lineOf({ providerId: 'gone' })] }, [])[0].providerName).toBe('gone');
  });
});

describe('modelSyncTotals', () => {
  it('adds each count over the providers and never one count to another', () => {
    const totals = modelSyncTotals({
      syncedAt: 'x',
      providers: [lineOf({ newModelsCount: 2, failedModelsCount: 1 }), lineOf({ newModelsCount: 1, failedModelsCount: 4, deactivatedModelsCount: 2 })],
    });

    expect(totals).toEqual({ newModels: 3, failedModels: 5, deactivatedModels: 2 });
  });

  it('is zero without providers', () => {
    expect(modelSyncTotals({ syncedAt: 'x', providers: [] })).toEqual({ newModels: 0, failedModels: 0, deactivatedModels: 0 });
  });
});
