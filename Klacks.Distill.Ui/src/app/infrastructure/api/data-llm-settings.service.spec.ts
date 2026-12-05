// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { LlmModel } from '../../domain/models/llm/llm-model.interface';
import { LlmProvider } from '../../domain/models/llm/llm-provider.interface';
import { ModelSyncLogEntry } from '../../domain/models/llm/model-sync-log-entry.interface';
import { ModelSyncResult } from '../../domain/models/llm/model-sync-result.interface';
import { ProviderDiscovery } from '../../domain/models/llm/provider-discovery.interface';
import { DataLlmSettingsService } from './data-llm-settings.service';

describe('DataLlmSettingsService', () => {
  let service: DataLlmSettingsService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(DataLlmSettingsService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('lists the providers with GET /api/llm/providers', () => {
    let providers: readonly LlmProvider[] | undefined;
    service.providers().subscribe((list) => (providers = list));

    http.expectOne({ method: 'GET', url: '/api/llm/providers' }).flush([
      {
        providerId: 'deepseek',
        providerName: 'DeepSeek',
        baseUrl: 'https://api.deepseek.com/v1/',
        apiVersion: '2024-06-01',
        priority: 3,
        requiresApiKey: true,
        hasApiKey: false,
        isEnabled: false,
      },
    ]);

    expect(providers?.map((provider) => provider.providerId)).toEqual(['deepseek']);
    expect(providers?.[0].apiVersion).toBe('2024-06-01');
    expect(providers?.[0].priority).toBe(3);
  });

  it('treats a provider of an older API, without apiVersion and priority, as no API version and priority 10', () => {
    let providers: readonly LlmProvider[] | undefined;
    service.providers().subscribe((list) => (providers = list));

    http.expectOne({ method: 'GET', url: '/api/llm/providers' }).flush([
      { providerId: 'deepseek', providerName: 'DeepSeek', baseUrl: null, requiresApiKey: true, hasApiKey: false, isEnabled: false },
    ]);

    expect(providers?.[0].apiVersion).toBeNull();
    expect(providers?.[0].priority).toBe(10);
  });

  it('keeps a priority of 0 sent by the API instead of replacing it with the default', () => {
    let providers: readonly LlmProvider[] | undefined;
    service.providers().subscribe((list) => (providers = list));

    http.expectOne({ method: 'GET', url: '/api/llm/providers' }).flush([
      { providerId: 'a', providerName: 'A', baseUrl: null, apiVersion: null, priority: 0, requiresApiKey: false, hasApiKey: false, isEnabled: true },
    ]);

    expect(providers?.[0].priority).toBe(0);
  });

  it('adds a provider with POST /api/llm/providers and exactly the given body', () => {
    const body = {
      providerId: 'my-ai',
      providerName: 'My AI',
      apiKey: 'sk-test',
      requiresApiKey: true,
      baseUrl: 'https://api.example.org/v1/',
      apiVersion: '2024-06-01',
      isEnabled: false,
      priority: 10,
    };
    service.addProvider(body).subscribe();

    const request = http.expectOne({ method: 'POST', url: '/api/llm/providers' });
    expect(request.request.body).toEqual(body);
    request.flush(null, { status: 204, statusText: 'No Content' });
  });

  it('deletes a provider with DELETE /api/llm/providers/{id}, the id as one encoded segment', () => {
    service.deleteProvider('my ai').subscribe();

    http.expectOne({ method: 'DELETE', url: '/api/llm/providers/my%20ai' }).flush(null, { status: 204, statusText: 'No Content' });
  });

  it('updates a provider with PUT /api/llm/providers/{id} and exactly the given body', () => {
    service.updateProvider('deepseek', { apiKey: 'sk-test', clearApiKey: false, requiresApiKey: true, priority: 10, isEnabled: true }).subscribe();

    const request = http.expectOne({ method: 'PUT', url: '/api/llm/providers/deepseek' });
    expect(request.request.body).toEqual({ apiKey: 'sk-test', clearApiKey: false, requiresApiKey: true, priority: 10, isEnabled: true });
    request.flush(null, { status: 204, statusText: 'No Content' });
  });

  it('puts the provider id into the path as one encoded segment', () => {
    service.updateProvider('a/b c', { clearApiKey: false, requiresApiKey: true, priority: 10, isEnabled: true }).subscribe();

    http.expectOne({ method: 'PUT', url: '/api/llm/providers/a%2Fb%20c' }).flush(null, { status: 204, statusText: 'No Content' });
  });

  it('lists the models with GET /api/llm/models', () => {
    let models: readonly LlmModel[] | undefined;
    service.models().subscribe((list) => (models = list));

    http.expectOne({ method: 'GET', url: '/api/llm/models' }).flush([
      { modelId: 'chat', modelName: 'Chat', apiModelId: 'deepseek-chat', providerId: 'deepseek', isEnabled: true, isDefault: true },
    ]);

    expect(models?.[0].isDefault).toBe(true);
  });

  it('adds a model with POST /api/llm/models', () => {
    const body = { modelId: 'meta-llama-3', modelName: 'Llama', apiModelId: 'meta/llama-3', providerId: 'ollama' };
    service.addModel(body).subscribe();

    const request = http.expectOne({ method: 'POST', url: '/api/llm/models' });
    expect(request.request.body).toEqual(body);
    request.flush(null, { status: 204, statusText: 'No Content' });
  });

  it('chooses the default model with PUT /api/llm/models/{id}/default', () => {
    service.setDefaultModel('chat').subscribe();

    http.expectOne({ method: 'PUT', url: '/api/llm/models/chat/default' }).flush(null, { status: 204, statusText: 'No Content' });
  });

  it('deletes a model with DELETE /api/llm/models/{id}', () => {
    service.deleteModel('chat').subscribe();

    http.expectOne({ method: 'DELETE', url: '/api/llm/models/chat' }).flush(null, { status: 204, statusText: 'No Content' });
  });

  it('encodes a model id as one path segment', () => {
    service.deleteModel('a b%').subscribe();

    http.expectOne({ method: 'DELETE', url: '/api/llm/models/a%20b%25' }).flush(null, { status: 204, statusText: 'No Content' });
  });

  describe('discoverProviders', () => {
    const discover = (webSearch?: boolean): { discovery: ProviderDiscovery | undefined } => {
      const holder: { discovery: ProviderDiscovery | undefined } = { discovery: undefined };
      service.discoverProviders(webSearch).subscribe((answer) => (holder.discovery = answer));
      return holder;
    };

    it('asks with POST /api/llm/providers/discover and no body, and reads the candidates', () => {
      const holder = discover();

      const request = http.expectOne({ method: 'POST', url: '/api/llm/providers/discover' });
      expect(request.request.body).toBeNull();
      request.flush({
        webSearch: 'NotAvailable',
        candidates: [
          {
            providerId: 'groq',
            providerName: 'Groq',
            baseUrl: 'https://api.groq.com/openai/v1/',
            apiVersion: null,
            requiresApiKey: true,
            docsUrl: 'https://console.groq.com/docs',
            source: 'Catalog',
            connectivity: 'ReachableNeedsKey',
          },
        ],
      });

      expect(holder.discovery).toEqual({
        webSearch: 'NotAvailable',
        candidates: [
          {
            providerId: 'groq',
            providerName: 'Groq',
            baseUrl: 'https://api.groq.com/openai/v1/',
            apiVersion: null,
            requiresApiKey: true,
            docsUrl: 'https://console.groq.com/docs',
            source: 'catalog',
            connectivity: 'ReachableNeedsKey',
          },
        ],
      });
    });

    it('sends no body when the web search is not asked for, also with false', () => {
      discover(false);

      const request = http.expectOne({ method: 'POST', url: '/api/llm/providers/discover' });
      expect(request.request.body).toBeNull();
      request.flush({ webSearch: 'NotAvailable', candidates: [] });
    });

    it('sends { webSearch: true } when the web search is asked for, and reads its state and the web candidates', () => {
      const holder = discover(true);

      const request = http.expectOne({ method: 'POST', url: '/api/llm/providers/discover' });
      expect(request.request.body).toEqual({ webSearch: true });
      request.flush({
        webSearch: 'Done',
        candidates: [
          { providerId: 'groq', providerName: 'Groq', source: 'Catalog', connectivity: 'Reachable' },
          { providerId: 'web-example-org', providerName: 'Example', source: 'Web', connectivity: 'ReachableNeedsKey' },
        ],
        webSearchTokensCharged: 900,
      });

      expect(holder.discovery?.webSearch).toBe('Done');
      expect(holder.discovery?.candidates.map((candidate) => [candidate.providerId, candidate.source])).toEqual([
        ['groq', 'catalog'],
        ['web-example-org', 'web'],
      ]);
    });

    it.each(['Done', 'SkippedBudget', 'NotConfigured', 'Failed', 'NotAvailable'])('keeps the web search state %s', (webSearch) => {
      const holder = discover(true);

      http.expectOne({ method: 'POST', url: '/api/llm/providers/discover' }).flush({ webSearch, candidates: [] });

      expect(holder.discovery?.webSearch).toBe(webSearch);
    });

    it('reads a missing web search state as NotAvailable and an unknown one as Failed', () => {
      const missing = discover(true);
      http.expectOne({ method: 'POST', url: '/api/llm/providers/discover' }).flush({ candidates: [] });
      const unknown = discover(true);
      http.expectOne({ method: 'POST', url: '/api/llm/providers/discover' }).flush({ webSearch: 'Sleeping', candidates: [] });

      expect(missing.discovery?.webSearch).toBe('NotAvailable');
      expect(unknown.discovery?.webSearch).toBe('Failed');
    });

    it('gives an empty list for an answer without candidates, an empty answer and no body', () => {
      for (const answer of [{ webSearch: 'NotAvailable' }, {}, null]) {
        const holder = discover();
        http.expectOne({ method: 'POST', url: '/api/llm/providers/discover' }).flush(answer);
        expect(holder.discovery).toEqual({ webSearch: 'NotAvailable', candidates: [] });
      }
    });

    it('keeps the order of the answer and reads an unknown connectivity as Unknown', () => {
      const holder = discover();

      http.expectOne({ method: 'POST', url: '/api/llm/providers/discover' }).flush({
        candidates: [
          { providerId: 'b', providerName: 'B', connectivity: 'Sleeping' },
          { providerId: 'a', providerName: 'A', connectivity: 'Unreachable' },
        ],
      });

      expect(holder.discovery?.candidates.map((candidate) => [candidate.providerId, candidate.connectivity])).toEqual([
        ['b', 'Unknown'],
        ['a', 'Unreachable'],
      ]);
    });
  });

  describe('the model switch, the model update and its log', () => {
    it('switches a model with PUT /api/llm/models/{modelId}/enabled and the body { isEnabled }, the id as an encoded path segment', () => {
      let done = false;
      service.setModelEnabled('my model', false).subscribe(() => (done = true));

      const request = http.expectOne({ method: 'PUT', url: '/api/llm/models/my%20model/enabled' });
      expect(request.request.body).toEqual({ isEnabled: false });
      request.flush(null, { status: 204, statusText: 'No Content' });
      expect(done).toBe(true);
    });

    it('runs the model update with one POST /api/llm/models/sync without a body and gives the answer as it is, with an unknown skipped value kept', () => {
      let answer: ModelSyncResult | undefined;
      service.syncModels().subscribe((result) => (answer = result));

      const request = http.expectOne({ method: 'POST', url: '/api/llm/models/sync' });
      expect(request.request.body).toBeNull();
      request.flush({
        syncedAt: '2026-11-29T10:00:00Z',
        providers: [
          { providerId: 'groq', newModelsCount: 2, failedModelsCount: 1, deactivatedModelsCount: 0, skipped: 'Sleeping', listIncomplete: true },
        ],
      });

      expect(answer?.syncedAt).toBe('2026-11-29T10:00:00Z');
      expect(answer?.providers[0].skipped).toBe('Sleeping');
      expect(answer?.providers[0].listIncomplete).toBe(true);
    });

    it('reads the log with GET /api/llm/models/sync-log and the limit as a query parameter', () => {
      let rows: readonly ModelSyncLogEntry[] | undefined;
      service.syncLog(20).subscribe((list) => (rows = list));

      http.expectOne({ method: 'GET', url: '/api/llm/models/sync-log?limit=20' }).flush([{ id: 'a' }]);

      expect(rows?.map((row) => row.id)).toEqual(['a']);
    });
  });
});
