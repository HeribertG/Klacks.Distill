// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { Signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { LlmModel } from '../../domain/models/llm/llm-model.interface';
import { LlmProvider } from '../../domain/models/llm/llm-provider.interface';
import { ProviderAddForm } from '../../domain/models/llm/provider-add-form.interface';
import { ProviderForm } from '../../domain/models/llm/provider-form.interface';
import { DistillSettings } from '../../domain/models/settings/distill-settings.interface';
import { AiSettingsPageService } from './ai-settings-page.service';

const SECRET = 'sk-secret-value-12345';
const NO_CONTENT = { status: 204, statusText: 'No Content' };

const provider = (overrides: Partial<LlmProvider> = {}): LlmProvider => ({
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

const model = (overrides: Partial<LlmModel> = {}): LlmModel => ({
  modelId: 'chat',
  modelName: 'Chat',
  apiModelId: 'deepseek-chat',
  providerId: 'deepseek',
  isEnabled: true,
  isDefault: true,
  ...overrides,
});

const settings: DistillSettings = { noteLanguage: 'de', dailyTokenBudget: 250000, tokensUsedToday: 1200 };

const form = (overrides: Partial<ProviderForm> = {}): ProviderForm => ({
  providerName: 'DeepSeek',
  apiKey: '',
  clearApiKey: false,
  requiresApiKey: true,
  baseUrl: 'https://api.deepseek.com/v1/',
  apiVersion: '',
  priority: 10,
  isEnabled: true,
  ...overrides,
});

const addForm = (overrides: Partial<ProviderAddForm> = {}): ProviderAddForm => ({
  providerId: 'my-ai',
  providerName: 'My AI',
  apiKey: '',
  requiresApiKey: true,
  baseUrl: 'https://api.example.org/v1/',
  apiVersion: '',
  isEnabled: false,
  priority: 10,
  ...overrides,
});

describe('AiSettingsPageService', () => {
  let service: AiSettingsPageService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), AiSettingsPageService],
    });
    service = TestBed.inject(AiSettingsPageService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  const one = (method: string, url: string): TestRequest => http.expectOne({ method, url });
  const loadAll = (): void => {
    service.load();
    one('GET', '/api/llm/providers').flush([provider()]);
    one('GET', '/api/llm/models').flush([model()]);
    one('GET', '/api/settings').flush(settings);
  };
  const settleReloads = (): void => {
    http.match('/api/llm/providers').filter((request) => !request.cancelled).forEach((request) => request.flush([]));
    http.match('/api/llm/models').filter((request) => !request.cancelled).forEach((request) => request.flush([]));
  };
  const reply = (request: TestRequest, status: number): void => {
    if (status === 0) {
      request.error(new ProgressEvent('error'));
      return;
    }
    request.flush(null, { status, statusText: 'x' });
  };
  const result = (write: ReturnType<AiSettingsPageService['addModel']>): { key: string | null | undefined } => {
    const holder: { key: string | null | undefined } = { key: undefined };
    write.subscribe((key) => (holder.key = key));
    return holder;
  };
  const outcomeOf = (
    write: ReturnType<AiSettingsPageService['saveProvider']>,
  ): { key: string | null | undefined; saved: boolean | undefined } => {
    const holder: { key: string | null | undefined; saved: boolean | undefined } = { key: undefined, saved: undefined };
    write.subscribe((outcome) => {
      holder.key = outcome.errorKey;
      holder.saved = outcome.saved;
    });
    return holder;
  };
  const signalSnapshot = (): string =>
    JSON.stringify([
      service.providers(),
      service.models(),
      service.settings(),
      service.loading(),
      service.loadErrorKey(),
    ]);

  describe('load', () => {
    it('loads the three lists and ends the loading state when all three answered', () => {
      service.load();
      expect(service.loading()).toBe(true);

      one('GET', '/api/llm/providers').flush([provider()]);
      expect(service.loading()).toBe(true);
      one('GET', '/api/llm/models').flush([model()]);
      one('GET', '/api/settings').flush(settings);

      expect(service.loading()).toBe(false);
      expect(service.providers().map((entry) => entry.providerId)).toEqual(['deepseek']);
      expect(service.models().map((entry) => entry.modelId)).toEqual(['chat']);
      expect(service.settings()).toEqual(settings);
      expect(service.loadErrorKey()).toBeNull();
    });

    it('shows the lists that loaded when one list fails, and names the failure', () => {
      service.load();
      one('GET', '/api/llm/providers').flush([provider()]);
      reply(one('GET', '/api/llm/models'), 500);
      one('GET', '/api/settings').flush(settings);

      expect(service.providers().length).toBe(1);
      expect(service.settings()).toEqual(settings);
      expect(service.models()).toEqual([]);
      expect(service.loadErrorKey()).toBe('errors.generic');
      expect(service.loading()).toBe(false);
    });

    it('says "not reachable" when the API does not answer', () => {
      service.load();
      reply(one('GET', '/api/llm/providers'), 0);
      one('GET', '/api/llm/models').flush([]);
      one('GET', '/api/settings').flush(settings);

      expect(service.loadErrorKey()).toBe('errors.unreachable');
    });

    it('ignores the answer of an older load when a newer one is running', () => {
      service.load();
      const older = http.match('/api/llm/models');
      service.load();
      const newer = http.match('/api/llm/models');
      http.match('/api/llm/providers').filter((request) => !request.cancelled).forEach((request) => request.flush([]));
      http.match('/api/settings').filter((request) => !request.cancelled).forEach((request) => request.flush(settings));

      newer[0].flush([model({ modelId: 'new' })]);
      expect(older[0].cancelled).toBe(true);

      expect(service.models().map((entry) => entry.modelId)).toEqual(['new']);
    });
  });

  describe('saveProvider', () => {
    it('sends the typed key, and reloads the providers and the models on success', () => {
      loadAll();
      const outcome = outcomeOf(service.saveProvider(provider(), form({ apiKey: SECRET })));

      const request = one('PUT', '/api/llm/providers/deepseek');
      expect(request.request.body).toEqual({ apiKey: SECRET, clearApiKey: false, requiresApiKey: true, priority: 10, isEnabled: true });
      request.flush(null, NO_CONTENT);

      expect(outcome.key).toBeNull();
      expect(outcome.saved).toBe(true);
      one('GET', '/api/llm/providers').flush([provider()]);
      one('GET', '/api/llm/models').flush([model()]);
    });

    it('sends no apiKey when the field was left empty', () => {
      loadAll();
      outcomeOf(service.saveProvider(provider(), form()));

      const request = one('PUT', '/api/llm/providers/deepseek');
      expect(Object.keys(request.request.body as object)).not.toContain('apiKey');
      request.flush(null, NO_CONTENT);
      http.match('/api/llm/providers').forEach((entry) => entry.flush([]));
      http.match('/api/llm/models').forEach((entry) => entry.flush([]));
    });

    it('sends clearApiKey and no key, and an unchanged address is not sent', () => {
      loadAll();
      outcomeOf(service.saveProvider(provider(), form({ apiKey: SECRET, clearApiKey: true })));

      const request = one('PUT', '/api/llm/providers/deepseek');
      expect(request.request.body).toEqual({ clearApiKey: true, requiresApiKey: true, priority: 10, isEnabled: true });
      request.flush(null, NO_CONTENT);
      http.match('/api/llm/providers').forEach((entry) => entry.flush([]));
      http.match('/api/llm/models').forEach((entry) => entry.flush([]));
    });

    it('sends a changed address', () => {
      loadAll();
      outcomeOf(service.saveProvider(provider(), form({ baseUrl: 'https://proxy.example.org/v1/', apiKey: SECRET })));

      const request = one('PUT', '/api/llm/providers/deepseek');
      expect(request.request.body).toEqual({
        apiKey: SECRET,
        clearApiKey: false,
        requiresApiKey: true,
        baseUrl: 'https://proxy.example.org/v1/',
        priority: 10,
        isEnabled: true,
      });
      request.flush(null, NO_CONTENT);
      http.match('/api/llm/providers').forEach((entry) => entry.flush([]));
      http.match('/api/llm/models').forEach((entry) => entry.flush([]));
    });

    it.each([
      [400, 'ai-settings.provider.error.invalid'],
      [404, 'ai-settings.provider.error.gone'],
      [500, 'errors.generic'],
      [0, 'errors.unreachable'],
    ])('answers status %i with the key %s', (status, key) => {
      loadAll();
      const outcome = outcomeOf(service.saveProvider(provider(), form({ apiKey: SECRET })));

      reply(one('PUT', '/api/llm/providers/deepseek'), status);

      expect(outcome.key).toBe(key);
      expect(outcome.saved).toBe(false);
      settleReloads();
    });

    it('says neither "saved" nor an error text when the session ended (401), and reloads nothing', () => {
      loadAll();
      const outcome = outcomeOf(service.saveProvider(provider(), form({ apiKey: SECRET })));

      reply(one('PUT', '/api/llm/providers/deepseek'), 401);

      expect(outcome).toEqual({ key: null, saved: false });
      http.expectNone('/api/llm/providers');
      http.expectNone('/api/llm/models');
    });

    it('reloads the lists after a 404 (the text promises it) and not after a 400', () => {
      loadAll();
      outcomeOf(service.saveProvider(provider(), form()));
      reply(one('PUT', '/api/llm/providers/deepseek'), 400);
      http.expectNone('/api/llm/providers');

      outcomeOf(service.saveProvider(provider(), form()));
      reply(one('PUT', '/api/llm/providers/deepseek'), 404);
      one('GET', '/api/llm/providers').flush([]);
      one('GET', '/api/llm/models').flush([]);
    });

    it('never keeps the key in any signal, after success or failure', () => {
      loadAll();
      outcomeOf(service.saveProvider(provider(), form({ apiKey: SECRET })));
      expect(signalSnapshot()).not.toContain(SECRET);
      one('PUT', '/api/llm/providers/deepseek').flush(null, NO_CONTENT);
      http.match('/api/llm/providers').forEach((entry) => entry.flush([provider()]));
      http.match('/api/llm/models').forEach((entry) => entry.flush([model()]));
      expect(signalSnapshot()).not.toContain(SECRET);

      const failed = outcomeOf(service.saveProvider(provider(), form({ apiKey: SECRET })));
      reply(one('PUT', '/api/llm/providers/deepseek'), 400);
      settleReloads();
      expect(failed.key).not.toContain(SECRET);
      expect(signalSnapshot()).not.toContain(SECRET);
    });
  });

  describe('addProvider', () => {
    it('sends the request of the form, with the typed key, and reloads the providers and the models on success', () => {
      loadAll();
      const outcome = outcomeOf(service.addProvider(addForm({ apiKey: ` ${SECRET} ` })));

      const request = one('POST', '/api/llm/providers');
      expect(request.request.body).toEqual({
        providerId: 'my-ai',
        providerName: 'My AI',
        apiKey: SECRET,
        requiresApiKey: true,
        baseUrl: 'https://api.example.org/v1/',
        isEnabled: false,
        priority: 10,
      });
      request.flush(null, NO_CONTENT);

      expect(outcome).toEqual({ key: null, saved: true });
      one('GET', '/api/llm/providers').flush([provider(), provider({ providerId: 'my-ai', providerName: 'My AI', isEnabled: false })]);
      one('GET', '/api/llm/models').flush([model()]);
      expect(service.providers().map((entry) => entry.providerId)).toEqual(['deepseek', 'my-ai']);
    });

    it.each([
      [400, 'ai-settings.provider.error.add-invalid'],
      [409, 'ai-settings.provider.error.exists'],
      [500, 'errors.generic'],
      [0, 'errors.unreachable'],
    ])('answers status %i with the key %s', (status, key) => {
      loadAll();
      const outcome = outcomeOf(service.addProvider(addForm({ apiKey: SECRET })));

      reply(one('POST', '/api/llm/providers'), status);

      expect(outcome).toEqual({ key, saved: false });
      settleReloads();
    });

    it('reloads the lists after a 409 (the list the owner saw is out of date) and not after a 400', () => {
      loadAll();
      outcomeOf(service.addProvider(addForm()));
      reply(one('POST', '/api/llm/providers'), 400);
      http.expectNone('/api/llm/providers');

      outcomeOf(service.addProvider(addForm()));
      reply(one('POST', '/api/llm/providers'), 409);
      one('GET', '/api/llm/providers').flush([]);
      one('GET', '/api/llm/models').flush([]);
    });

    it('says neither "saved" nor an error text when the session ended (401), and reloads nothing', () => {
      loadAll();
      const outcome = outcomeOf(service.addProvider(addForm({ apiKey: SECRET })));

      reply(one('POST', '/api/llm/providers'), 401);

      expect(outcome).toEqual({ key: null, saved: false });
      http.expectNone('/api/llm/providers');
      http.expectNone('/api/llm/models');
    });

    it('never keeps the key in any signal or in the answer, after success or failure', () => {
      loadAll();
      outcomeOf(service.addProvider(addForm({ apiKey: SECRET })));
      expect(signalSnapshot()).not.toContain(SECRET);
      one('POST', '/api/llm/providers').flush(null, NO_CONTENT);
      http.match('/api/llm/providers').forEach((entry) => entry.flush([provider()]));
      http.match('/api/llm/models').forEach((entry) => entry.flush([model()]));
      expect(signalSnapshot()).not.toContain(SECRET);

      const failed = outcomeOf(service.addProvider(addForm({ apiKey: SECRET })));
      reply(one('POST', '/api/llm/providers'), 400);
      expect(failed.key).not.toContain(SECRET);
      expect(signalSnapshot()).not.toContain(SECRET);
    });
  });

  describe('deleteProvider', () => {
    it('deletes the provider and reloads the providers AND the models, because the models go with it', () => {
      loadAll();
      const outcome = result(service.deleteProvider('deepseek'));

      one('DELETE', '/api/llm/providers/deepseek').flush(null, NO_CONTENT);

      expect(outcome.key).toBeNull();
      one('GET', '/api/llm/providers').flush([]);
      one('GET', '/api/llm/models').flush([]);
      expect(service.providers()).toEqual([]);
      expect(service.models()).toEqual([]);
    });

    it.each([
      [404, 'ai-settings.provider.error.gone'],
      [409, 'ai-settings.provider.error.is-default'],
      [500, 'errors.generic'],
      [0, 'errors.unreachable'],
    ])('maps status %i of deleting to %s', (status, key) => {
      loadAll();
      const outcome = result(service.deleteProvider('deepseek'));

      reply(one('DELETE', '/api/llm/providers/deepseek'), status);

      expect(outcome.key).toBe(key);
      settleReloads();
    });

    it('reloads both lists after a 404 or 409 and none after a 500', () => {
      loadAll();
      result(service.deleteProvider('deepseek'));
      reply(one('DELETE', '/api/llm/providers/deepseek'), 500);
      http.expectNone('/api/llm/providers');
      http.expectNone('/api/llm/models');

      result(service.deleteProvider('deepseek'));
      reply(one('DELETE', '/api/llm/providers/deepseek'), 409);
      one('GET', '/api/llm/providers').flush([provider()]);
      one('GET', '/api/llm/models').flush([model()]);
    });
  });

  describe('models', () => {
    const request = { modelId: 'llama', modelName: 'Llama', apiModelId: 'meta/llama-3', providerId: 'ollama' };

    it('adds a model and reloads the models', () => {
      loadAll();
      const outcome = result(service.addModel(request));

      const post = one('POST', '/api/llm/models');
      expect(post.request.body).toEqual(request);
      post.flush(null, NO_CONTENT);

      expect(outcome.key).toBeNull();
      one('GET', '/api/llm/models').flush([model()]);
    });

    it.each([
      [400, 'ai-settings.model.error.invalid'],
      [404, 'ai-settings.model.error.unknown-provider'],
      [409, 'ai-settings.model.error.exists'],
    ])('maps %i of adding a model to %s', (status, key) => {
      loadAll();
      const outcome = result(service.addModel(request));

      reply(one('POST', '/api/llm/models'), status);

      expect(outcome.key).toBe(key);
      http.match('/api/llm/models').forEach((entry) => entry.flush([]));
    });

    it('makes a model the default and reloads the models', () => {
      loadAll();
      const outcome = result(service.setDefaultModel('chat'));

      one('PUT', '/api/llm/models/chat/default').flush(null, NO_CONTENT);

      expect(outcome.key).toBeNull();
      one('GET', '/api/llm/models').flush([model()]);
    });

    it.each([
      [404, 'ai-settings.model.error.gone'],
      [409, 'ai-settings.model.error.not-usable'],
    ])('maps %i of choosing the default to %s', (status, key) => {
      loadAll();
      const outcome = result(service.setDefaultModel('chat'));

      reply(one('PUT', '/api/llm/models/chat/default'), status);

      expect(outcome.key).toBe(key);
      http.match('/api/llm/models').forEach((entry) => entry.flush([]));
    });

    it('deletes a model and reloads the models', () => {
      loadAll();
      const outcome = result(service.deleteModel('chat'));

      one('DELETE', '/api/llm/models/chat').flush(null, NO_CONTENT);

      expect(outcome.key).toBeNull();
      one('GET', '/api/llm/models').flush([]);
    });

    it('explains a 409 of deleting as "this is the default model"', () => {
      loadAll();
      const outcome = result(service.deleteModel('chat'));

      reply(one('DELETE', '/api/llm/models/chat'), 409);

      expect(outcome.key).toBe('ai-settings.model.error.is-default');
      http.match('/api/llm/models').forEach((entry) => entry.flush([model()]));
    });

    it('maps 404 of deleting to "gone"', () => {
      loadAll();
      const outcome = result(service.deleteModel('chat'));

      reply(one('DELETE', '/api/llm/models/chat'), 404);

      expect(outcome.key).toBe('ai-settings.model.error.gone');
      http.match('/api/llm/models').forEach((entry) => entry.flush([]));
    });
  });

  describe('saveSettings', () => {
    it('sends the two values and reloads the settings, also a budget of 0', () => {
      loadAll();
      const outcome = result(service.saveSettings({ noteLanguage: 'en', dailyTokenBudget: 0 }));

      const put = one('PUT', '/api/settings');
      expect(put.request.body).toEqual({ noteLanguage: 'en', dailyTokenBudget: 0 });
      put.flush(null, NO_CONTENT);

      expect(outcome.key).toBeNull();
      one('GET', '/api/settings').flush({ ...settings, noteLanguage: 'en', dailyTokenBudget: 0 });
      expect(service.settings()?.dailyTokenBudget).toBe(0);
    });

    it('maps 400 to the "not accepted" text and does not reload', () => {
      loadAll();
      const outcome = result(service.saveSettings({ noteLanguage: 'en', dailyTokenBudget: 5 }));

      reply(one('PUT', '/api/settings'), 400);

      expect(outcome.key).toBe('ai-settings.general.error.invalid');
      http.expectNone('/api/settings');
    });
  });

  it('exposes read-only signals', () => {
    const exposed: Signal<unknown>[] = [service.providers, service.models, service.settings, service.loading, service.loadErrorKey];
    expect(exposed.every((entry) => typeof entry === 'function')).toBe(true);
    expect('set' in service.providers).toBe(false);
  });
});
