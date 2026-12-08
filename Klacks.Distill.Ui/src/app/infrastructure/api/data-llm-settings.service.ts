// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the AI providers and models: list the providers (a provider without apiVersion or priority, as an older API
 * lists it, gets null and the default priority), add, update and delete a provider (the key is write-only: it goes to the
 * server and never comes back), discover the providers that are not stored yet (the plain call sends no body and only reads the
 * catalog; with webSearch it sends { webSearch: true } and the API also runs one web search, which can take up to a minute; an
 * answer without candidates is an empty list), list the models, add a model, choose the default model, delete a model, switch a model on or off by hand, run the
 * model update (one POST without a body and without a retry; it answers when the update is done, which can take minutes) and
 * read the log of the model update, and read whether the IT locked the providers.
 */
import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { map, Observable } from 'rxjs';
import {
  ApiRoutes,
  llmModelDefaultUrl,
  llmModelEnabledUrl,
  llmModelUrl,
  llmProviderModelsSyncUrl,
  llmProviderUrl,
} from '../../domain/constants/api-routes.constants';
import { normalizeProvider } from '../../domain/helpers/normalize-provider.helper';
import { normalizeProviderDiscovery } from '../../domain/helpers/normalize-provider-discovery.helper';
import { AddLlmModelRequest } from '../../domain/models/llm/add-llm-model-request.interface';
import { AddLlmProviderRequest } from '../../domain/models/llm/add-llm-provider-request.interface';
import { LlmAdministration } from '../../domain/models/llm/llm-administration.interface';
import { LlmModel } from '../../domain/models/llm/llm-model.interface';
import { LlmProvider } from '../../domain/models/llm/llm-provider.interface';
import { ModelSyncLogEntry } from '../../domain/models/llm/model-sync-log-entry.interface';
import { ModelSyncResult } from '../../domain/models/llm/model-sync-result.interface';
import { LlmProviderWire } from '../../domain/models/llm/llm-provider-wire.interface';
import { ProviderDiscoverRequest } from '../../domain/models/llm/provider-discover-request.interface';
import { ProviderDiscovery } from '../../domain/models/llm/provider-discovery.interface';
import { ProviderDiscoveryWire } from '../../domain/models/llm/provider-discovery-wire.interface';
import { SetModelEnabledRequest } from '../../domain/models/llm/set-model-enabled-request.interface';
import { UpdateLlmProviderRequest } from '../../domain/models/llm/update-llm-provider-request.interface';

@Injectable({ providedIn: 'root' })
export class DataLlmSettingsService {
  private readonly http = inject(HttpClient);

  providers(): Observable<readonly LlmProvider[]> {
    return this.http.get<readonly LlmProviderWire[]>(ApiRoutes.LLM_PROVIDERS).pipe(map((list) => list.map(normalizeProvider)));
  }

  administration(): Observable<LlmAdministration> {
    return this.http.get<LlmAdministration>(ApiRoutes.LLM_ADMINISTRATION);
  }

  addProvider(body: AddLlmProviderRequest): Observable<void> {
    return this.http.post<void>(ApiRoutes.LLM_PROVIDERS, body);
  }

  updateProvider(providerId: string, body: UpdateLlmProviderRequest): Observable<void> {
    return this.http.put<void>(llmProviderUrl(providerId), body);
  }

  deleteProvider(providerId: string): Observable<void> {
    return this.http.delete<void>(llmProviderUrl(providerId));
  }

  discoverProviders(webSearch = false): Observable<ProviderDiscovery> {
    const body: ProviderDiscoverRequest | null = webSearch ? { webSearch: true } : null;
    return this.http.post<ProviderDiscoveryWire | null>(ApiRoutes.LLM_PROVIDERS_DISCOVER, body).pipe(map(normalizeProviderDiscovery));
  }

  models(): Observable<readonly LlmModel[]> {
    return this.http.get<readonly LlmModel[]>(ApiRoutes.LLM_MODELS);
  }

  addModel(body: AddLlmModelRequest): Observable<void> {
    return this.http.post<void>(ApiRoutes.LLM_MODELS, body);
  }

  setDefaultModel(modelId: string): Observable<void> {
    return this.http.put<void>(llmModelDefaultUrl(modelId), null);
  }

  deleteModel(modelId: string): Observable<void> {
    return this.http.delete<void>(llmModelUrl(modelId));
  }

  setModelEnabled(modelId: string, isEnabled: boolean): Observable<void> {
    const body: SetModelEnabledRequest = { isEnabled };
    return this.http.put<void>(llmModelEnabledUrl(modelId), body);
  }

  syncModels(): Observable<ModelSyncResult> {
    return this.http.post<ModelSyncResult>(ApiRoutes.LLM_MODELS_SYNC, null);
  }

  syncProviderModels(providerId: string): Observable<ModelSyncResult> {
    return this.http.post<ModelSyncResult>(llmProviderModelsSyncUrl(providerId), null);
  }

  syncLog(limit: number): Observable<readonly ModelSyncLogEntry[]> {
    return this.http.get<readonly ModelSyncLogEntry[]>(ApiRoutes.LLM_MODELS_SYNC_LOG, { params: new HttpParams().set('limit', limit) });
  }
}
