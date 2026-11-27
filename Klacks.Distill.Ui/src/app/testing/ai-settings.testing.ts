// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Fixtures and helpers shared by the specs of the AI settings page: provider, model and settings objects, the
 * translation providers for English, and short DOM helpers.
 */
import { importProvidersFrom } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { TranslateLoader, TranslateModule, TranslateService } from '@ngx-translate/core';
import { LlmModel } from '../domain/models/llm/llm-model.interface';
import { LlmProvider } from '../domain/models/llm/llm-provider.interface';
import { DistillSettings } from '../domain/models/settings/distill-settings.interface';
import { DistillTranslateLoader } from '../infrastructure/i18n/distill-translate-loader';

export const SECRET_KEY = 'sk-secret-value-12345';

export const providerOf = (overrides: Partial<LlmProvider> = {}): LlmProvider => ({
  providerId: 'deepseek',
  providerName: 'DeepSeek',
  baseUrl: 'https://api.deepseek.com/v1/',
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

export const settingsOf = (overrides: Partial<DistillSettings> = {}): DistillSettings => ({
  noteLanguage: 'de',
  dailyTokenBudget: 250000,
  tokensUsedToday: 1200,
  ...overrides,
});

export const englishTranslation = () => importProvidersFrom(TranslateModule.forRoot({ loader: { provide: TranslateLoader, useClass: DistillTranslateLoader } }));

export const useEnglish = (): void => {
  TestBed.inject(TranslateService).use('en');
};

export const textOf = (element: Element | null): string => (element?.textContent ?? '').replace(/\s+/g, ' ').trim();

export const typeInto = (input: HTMLInputElement | HTMLSelectElement, value: string): void => {
  input.value = value;
  input.dispatchEvent(new Event('input', { bubbles: true }));
  input.dispatchEvent(new Event('change', { bubbles: true }));
};

export const settle = async (fixture: { detectChanges: () => void; whenStable: () => Promise<unknown> }): Promise<void> => {
  fixture.detectChanges();
  await fixture.whenStable();
  fixture.detectChanges();
  await fixture.whenStable();
};
