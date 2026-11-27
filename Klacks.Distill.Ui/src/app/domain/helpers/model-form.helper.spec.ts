// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { AddLlmModelRequest } from '../models/llm/add-llm-model-request.interface';
import { modelFormErrorKey, suggestModelId } from './model-form.helper';

const request = (overrides: Partial<AddLlmModelRequest> = {}): AddLlmModelRequest => ({
  modelId: 'deepseek-chat',
  modelName: 'DeepSeek Chat',
  apiModelId: 'deepseek-chat',
  providerId: 'deepseek',
  ...overrides,
});

describe('suggestModelId', () => {
  it('takes the name at the provider', () => {
    expect(suggestModelId('deepseek-chat')).toBe('deepseek-chat');
  });

  it('replaces a slash, which an id in Distill must not contain', () => {
    expect(suggestModelId('meta/llama-3')).toBe('meta-llama-3');
  });

  it('trims the name', () => {
    expect(suggestModelId('  gpt-4o ')).toBe('gpt-4o');
  });
});

describe('modelFormErrorKey', () => {
  it('accepts a complete form, also with a slash in the name at the provider', () => {
    expect(modelFormErrorKey(request())).toBeNull();
    expect(modelFormErrorKey(request({ apiModelId: 'meta/llama-3', modelId: 'meta-llama-3' }))).toBeNull();
  });

  it.each(['modelId', 'modelName', 'apiModelId', 'providerId'] as const)('asks to fill in %s when it is empty or blank', (field) => {
    expect(modelFormErrorKey(request({ [field]: '' }))).toBe('ai-settings.model.error.required');
    expect(modelFormErrorKey(request({ [field]: '   ' }))).toBe('ai-settings.model.error.required');
  });

  it('refuses an id with a slash', () => {
    expect(modelFormErrorKey(request({ modelId: 'meta/llama-3' }))).toBe('ai-settings.model.error.id-invalid');
  });

  it('refuses an id that consists only of dots', () => {
    expect(modelFormErrorKey(request({ modelId: '..' }))).toBe('ai-settings.model.error.id-invalid');
    expect(modelFormErrorKey(request({ modelId: ' . ' }))).toBe('ai-settings.model.error.id-invalid');
    expect(modelFormErrorKey(request({ modelId: '.a.' }))).toBeNull();
  });

  it('refuses entries above the length limits of the API', () => {
    expect(modelFormErrorKey(request({ modelId: 'a'.repeat(101) }))).toBe('ai-settings.model.error.too-long');
    expect(modelFormErrorKey(request({ apiModelId: 'a'.repeat(101) }))).toBe('ai-settings.model.error.too-long');
    expect(modelFormErrorKey(request({ modelName: 'a'.repeat(201) }))).toBe('ai-settings.model.error.too-long');
    expect(modelFormErrorKey(request({ modelId: 'a'.repeat(100), apiModelId: 'a'.repeat(100), modelName: 'a'.repeat(200) }))).toBeNull();
  });
});
