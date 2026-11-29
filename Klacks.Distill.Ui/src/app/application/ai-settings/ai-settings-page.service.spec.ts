// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { Signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { LlmModel } from '../../domain/models/llm/llm-model.interface';
import { LlmProvider } from '../../domain/models/llm/llm-provider.interface';
import { ProviderCandidate } from '../../domain/models/llm/provider-candidate.interface';
import { ProviderAddForm } from '../../domain/models/llm/provider-add-form.interface';
import { ProviderForm } from '../../domain/models/llm/provider-form.interface';
import { DistillSettings } from '../../domain/models/settings/distill-settings.interface';
import { AiSettingsPageService } from './ai-settings-page.service';
import { CandidateImportResult } from './candidate-import-result.interface';
import { ProviderDiscoveryOutcome } from './provider-discovery-outcome.interface';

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

  describe('a refused provider request (400)', () => {
    const refuse = (request: TestRequest, field: string): void => {
      request.flush({ title: 'x', status: 400, errors: { [field]: ['Server text'] } }, { status: 400, statusText: 'Bad Request' });
    };

    it.each([
      ['BaseUrl', 'ai-settings.provider.error.address-not-allowed'],
      ['ProviderName', 'ai-settings.provider.error.name-required'],
      ['ApiVersion', 'ai-settings.provider.error.api-version'],
      ['Priority', 'ai-settings.provider.error.priority'],
      ['ApiKey', 'ai-settings.provider.error.too-long'],
    ])('names the text of the field %s when saving', (field, key) => {
      const holder = outcomeOf(service.saveProvider(provider(), form()));
      refuse(one('PUT', '/api/llm/providers/deepseek'), field);

      expect(holder).toEqual({ key, saved: false });
    });

    it.each([
      ['ProviderId', 'ai-settings.provider.error.id-invalid'],
      ['BaseUrl', 'ai-settings.provider.error.address-not-allowed'],
    ])('names the text of the field %s when adding', (field, key) => {
      const holder = outcomeOf(service.addProvider(addForm()));
      refuse(one('POST', '/api/llm/providers'), field);

      expect(holder).toEqual({ key, saved: false });
    });

    it('keeps the general text when the body names no known field', () => {
      const saved = outcomeOf(service.saveProvider(provider(), form()));
      one('PUT', '/api/llm/providers/deepseek').flush({ title: 'x', status: 400 }, { status: 400, statusText: 'Bad Request' });
      const added = outcomeOf(service.addProvider(addForm()));
      one('POST', '/api/llm/providers').flush(null, { status: 400, statusText: 'Bad Request' });

      expect(saved.key).toBe('ai-settings.provider.error.invalid');
      expect(added.key).toBe('ai-settings.provider.error.add-invalid');
    });

    it('does not map a field name for another call: a model with a bad ProviderId keeps the model text', () => {
      const holder = result(service.addModel({ modelId: 'm', modelName: 'M', apiModelId: 'm', providerId: '' }));
      refuse(one('POST', '/api/llm/models'), 'ProviderId');

      expect(holder.key).toBe('ai-settings.model.error.invalid');
    });
  });

  describe('discoverProviders', () => {
    const outcome = (): { value: ProviderDiscoveryOutcome | undefined } => {
      const holder: { value: ProviderDiscoveryOutcome | undefined } = { value: undefined };
      service.discoverProviders().subscribe((value) => (holder.value = value));
      return holder;
    };

    it('gives the candidates and no error, and reloads nothing', () => {
      const holder = outcome();
      one('POST', '/api/llm/providers/discover').flush({ candidates: [{ providerId: 'groq', providerName: 'Groq', connectivity: 'Reachable' }] });

      expect(holder.value?.candidates.map((candidate) => candidate.providerId)).toEqual(['groq']);
      expect(holder.value?.errorKey).toBeNull();
      expect(holder.value?.sessionEnded).toBe(false);
      http.expectNone('/api/llm/providers');
    });

    it('gives an empty list for an answer without candidates', () => {
      const holder = outcome();
      one('POST', '/api/llm/providers/discover').flush({ webSearch: 'NotAvailable' });

      expect(holder.value).toEqual({ candidates: [], errorKey: null, sessionEnded: false });
    });

    it('names the failure by its status: the general text, and "not reachable" for no answer', () => {
      const failed = outcome();
      reply(one('POST', '/api/llm/providers/discover'), 500);
      const silent = outcome();
      reply(one('POST', '/api/llm/providers/discover'), 0);

      expect(failed.value).toEqual({ candidates: [], errorKey: 'errors.generic', sessionEnded: false });
      expect(silent.value).toEqual({ candidates: [], errorKey: 'errors.unreachable', sessionEnded: false });
    });

    it('says no text when the session ended (401)', () => {
      const holder = outcome();
      reply(one('POST', '/api/llm/providers/discover'), 401);

      expect(holder.value).toEqual({ candidates: [], errorKey: null, sessionEnded: true });
    });
  });

  describe('importProviders', () => {
    const candidate = (providerId: string, overrides: Partial<ProviderCandidate> = {}): ProviderCandidate => ({
      providerId,
      providerName: providerId.toUpperCase(),
      baseUrl: `https://${providerId}.example.org/v1/`,
      apiVersion: null,
      requiresApiKey: true,
      docsUrl: null,
      connectivity: 'Reachable',
      ...overrides,
    });
    const run = (
      candidates: readonly ProviderCandidate[],
    ): { results: CandidateImportResult[]; completed: boolean; unsubscribe: () => void } => {
      const holder = { results: [] as CandidateImportResult[], completed: false, unsubscribe: (): void => undefined };
      const subscription = service.importProviders(candidates).subscribe({
        next: (value) => holder.results.push(value),
        complete: () => (holder.completed = true),
      });
      holder.unsubscribe = () => subscription.unsubscribe();
      return holder;
    };

    it('creates the chosen providers one after the other, switched off, with priority 10 and no key', () => {
      const holder = run([candidate('a'), candidate('b', { apiVersion: '2023-06-01' })]);

      const first = one('POST', '/api/llm/providers');
      expect(first.request.body).toEqual({
        providerId: 'a',
        providerName: 'A',
        requiresApiKey: true,
        baseUrl: 'https://a.example.org/v1/',
        isEnabled: false,
        priority: 10,
      });
      http.expectNone({ method: 'POST', url: '/api/llm/providers' });
      first.flush(null, NO_CONTENT);
      const second = one('POST', '/api/llm/providers');
      expect(second.request.body).toMatchObject({ providerId: 'b', apiVersion: '2023-06-01', isEnabled: false, priority: 10 });
      expect(Object.keys(second.request.body as object)).not.toContain('apiKey');
      second.flush(null, NO_CONTENT);

      expect(holder.results.map((entry) => [entry.providerId, entry.status])).toEqual([
        ['a', 'created'],
        ['b', 'created'],
      ]);
      expect(holder.completed).toBe(true);
      settleReloads();
    });

    it('reloads the providers and the models once, at the end, when at least one was created', () => {
      const holder = run([candidate('a'), candidate('b')]);

      one('POST', '/api/llm/providers').flush(null, NO_CONTENT);
      http.expectNone({ method: 'GET', url: '/api/llm/providers' });
      one('POST', '/api/llm/providers').flush(null, NO_CONTENT);

      expect(holder.completed).toBe(true);
      expect(http.match({ method: 'GET', url: '/api/llm/providers' }).length).toBe(1);
      expect(http.match({ method: 'GET', url: '/api/llm/models' }).length).toBe(1);
      settleReloads();
    });

    it('goes on after a 409 (exists) and an error in the middle, collects each result and reloads once', () => {
      const holder = run([candidate('a'), candidate('b'), candidate('c'), candidate('d')]);

      one('POST', '/api/llm/providers').flush(null, NO_CONTENT);
      reply(one('POST', '/api/llm/providers'), 409);
      reply(one('POST', '/api/llm/providers'), 500);
      one('POST', '/api/llm/providers').flush(null, NO_CONTENT);

      expect(holder.results.map((entry) => [entry.providerId, entry.status, entry.errorKey])).toEqual([
        ['a', 'created', null],
        ['b', 'exists', null],
        ['c', 'failed', 'errors.generic'],
        ['d', 'created', null],
      ]);
      expect(holder.completed).toBe(true);
      expect(http.match({ method: 'GET', url: '/api/llm/providers' }).length).toBe(1);
      settleReloads();
    });

    it('names a failure by its status, with the field of a 400, and says "not reachable" for no answer', () => {
      const holder = run([candidate('a'), candidate('b'), candidate('c')]);

      one('POST', '/api/llm/providers').flush({ errors: { BaseUrl: ['x'] } }, { status: 400, statusText: 'Bad Request' });
      reply(one('POST', '/api/llm/providers'), 400);
      reply(one('POST', '/api/llm/providers'), 0);

      expect(holder.results.map((entry) => entry.errorKey)).toEqual([
        'ai-settings.provider.error.address-not-allowed',
        'ai-settings.provider.error.add-invalid',
        'errors.unreachable',
      ]);
      http.expectNone({ method: 'GET', url: '/api/llm/providers' });
    });

    it('does not reload when nothing was created', () => {
      const holder = run([candidate('a'), candidate('b')]);

      reply(one('POST', '/api/llm/providers'), 409);
      reply(one('POST', '/api/llm/providers'), 500);

      expect(holder.completed).toBe(true);
      http.expectNone({ method: 'GET', url: '/api/llm/providers' });
      http.expectNone({ method: 'GET', url: '/api/llm/models' });
    });

    it('stops at a 401 with no text, sends no further request and reloads nothing', () => {
      const holder = run([candidate('a'), candidate('b'), candidate('c')]);

      reply(one('POST', '/api/llm/providers'), 401);

      expect(holder.results).toEqual([
        { providerId: 'a', providerName: 'A', status: 'failed', errorKey: null, sessionEnded: true, apiUnreachable: false },
      ]);
      expect(holder.completed).toBe(true);
      http.expectNone({ method: 'POST', url: '/api/llm/providers' });
      http.expectNone({ method: 'GET', url: '/api/llm/providers' });
    });

    it('stops at the first request the API does not answer and reports the rest as skipped, without sending them', () => {
      const holder = run([candidate('a'), candidate('b'), candidate('c'), candidate('d')]);

      one('POST', '/api/llm/providers').flush(null, NO_CONTENT);
      reply(one('POST', '/api/llm/providers'), 0);

      expect(holder.results.map((entry) => [entry.providerId, entry.status, entry.errorKey, entry.apiUnreachable])).toEqual([
        ['a', 'created', null, false],
        ['b', 'failed', 'errors.unreachable', true],
        ['c', 'skipped', null, false],
        ['d', 'skipped', null, false],
      ]);
      expect(holder.results.some((entry) => entry.sessionEnded)).toBe(false);
      expect(holder.completed).toBe(true);
      http.expectNone({ method: 'POST', url: '/api/llm/providers' });
      expect(http.match({ method: 'GET', url: '/api/llm/providers' }).length).toBe(1);
      settleReloads();
    });

    it('does not stop at a refusal that is no missing answer', () => {
      const holder = run([candidate('a'), candidate('b')]);

      reply(one('POST', '/api/llm/providers'), 500);
      one('POST', '/api/llm/providers').flush(null, NO_CONTENT);

      expect(holder.results.map((entry) => [entry.status, entry.apiUnreachable])).toEqual([
        ['failed', false],
        ['created', false],
      ]);
      settleReloads();
    });

    it('stops sending when the asker leaves, and still reloads once for what was created', () => {
      const holder = run([candidate('a'), candidate('b'), candidate('c')]);

      one('POST', '/api/llm/providers').flush(null, NO_CONTENT);
      holder.unsubscribe();

      expect(http.match({ method: 'POST', url: '/api/llm/providers' }).filter((request) => !request.cancelled).length).toBe(0);
      expect(http.match({ method: 'GET', url: '/api/llm/providers' }).length).toBe(1);
      settleReloads();
    });

    it('sends one request series per subscription', () => {
      const first = run([candidate('a')]);
      one('POST', '/api/llm/providers').flush(null, NO_CONTENT);
      const second = run([candidate('a')]);
      reply(one('POST', '/api/llm/providers'), 409);

      expect(first.results[0].status).toBe('created');
      expect(second.results[0].status).toBe('exists');
      settleReloads();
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
