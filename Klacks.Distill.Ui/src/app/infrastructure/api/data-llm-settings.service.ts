// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the AI providers and models: list the providers (a provider without apiVersion or priority, as an older API
 * lists it, gets null and the default priority), add, update and delete a provider (the key is write-only: it goes to the
 * server and never comes back), list the models, add a model, choose the default model, delete a model.
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { map, Observable } from 'rxjs';
import { ApiRoutes, llmModelDefaultUrl, llmModelUrl, llmProviderUrl } from '../../domain/constants/api-routes.constants';
import { normalizeProvider } from '../../domain/helpers/normalize-provider.helper';
import { AddLlmModelRequest } from '../../domain/models/llm/add-llm-model-request.interface';
import { AddLlmProviderRequest } from '../../domain/models/llm/add-llm-provider-request.interface';
import { LlmModel } from '../../domain/models/llm/llm-model.interface';
import { LlmProvider } from '../../domain/models/llm/llm-provider.interface';
import { LlmProviderWire } from '../../domain/models/llm/llm-provider-wire.interface';
import { UpdateLlmProviderRequest } from '../../domain/models/llm/update-llm-provider-request.interface';

@Injectable({ providedIn: 'root' })
export class DataLlmSettingsService {
  private readonly http = inject(HttpClient);

  providers(): Observable<readonly LlmProvider[]> {
    return this.http.get<readonly LlmProviderWire[]>(ApiRoutes.LLM_PROVIDERS).pipe(map((list) => list.map(normalizeProvider)));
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
}
