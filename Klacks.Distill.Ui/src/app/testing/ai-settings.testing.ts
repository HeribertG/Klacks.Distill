// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Fixtures shared by the specs of the AI settings page: provider, model and settings objects with sensible defaults.
 */
import { BriefingSettings } from '../domain/models/settings/briefing-settings.interface';
import { LlmModel } from '../domain/models/llm/llm-model.interface';
import { LlmProvider } from '../domain/models/llm/llm-provider.interface';
import { DistillSettings } from '../domain/models/settings/distill-settings.interface';
import { PollingSettings } from '../domain/models/settings/polling-settings.interface';

export const providerOf = (overrides: Partial<LlmProvider> = {}): LlmProvider => ({
  providerId: 'deepseek',
  providerName: 'DeepSeek',
  baseUrl: 'https://api.deepseek.com/v1/',
  apiVersion: null,
  priority: 10,
  requiresApiKey: true,
  hasApiKey: true,
  isEnabled: true,
  ...overrides,
});

export const modelOf = (overrides: Partial<LlmModel> = {}): LlmModel => ({
  modelId: 'chat',
  modelName: 'Chat',
  apiModelId: 'deepseek-chat',
  providerId: 'deepseek',
  isEnabled: true,
  isDefault: false,
  ...overrides,
});

export const briefingSettingsOf = (overrides: Partial<BriefingSettings> = {}): BriefingSettings => ({
  sentenceEnabled: true,
  pauseHours: 3,
  ...overrides,
});

export const pollingSettingsOf = (overrides: Partial<PollingSettings> = {}): PollingSettings => ({
  autoPollingEnabled: true,
  pollIntervalMinutes: 15,
  disabledByServer: false,
  ...overrides,
});

export const settingsOf = (overrides: Partial<DistillSettings> = {}): DistillSettings => ({
  noteLanguage: 'de',
  dailyTokenBudget: 250000,
  tokensUsedToday: 1200,
  startGreeting: 'Model',
  ...overrides,
});
