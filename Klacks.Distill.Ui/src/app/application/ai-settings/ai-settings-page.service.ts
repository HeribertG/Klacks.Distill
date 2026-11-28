// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Data flow of the section "KI" of the settings page: the providers, the models and the general settings. Each list loads on its
 * own, so one failing list does not hide the others. Every write returns null when it worked, else the i18n key of the
 * error text; it reloads what it changed (a 404 or 409 also reloads, because the list the owner saw is out of date). Saving
 * or adding a provider returns an outcome instead: saved, or the i18n key, or neither when the session ended (401, the
 * sign-in page takes over and says nothing). Adding or deleting a provider reloads the providers and the models, because the
 * models of a provider go with it.
 * The API key typed for a provider only passes through saveProvider and addProvider into the request body; it is never
 * stored here.
 * Provided by the page component, so everything ends with the page.
 * @param providers - The AI providers, without keys (only whether a key is stored)
 * @param models - The configured models
 * @param settings - The effective settings with today's token use; null before the first answer
 * @param loading - True while any of the three lists loads
 * @param loadErrorKey - i18n key of the first list that failed to load; null when none failed
 * @param defaultModelProblem - Why the default model cannot write notes; null when it can or while providers or models are
 * not known (not loaded yet, or their last read failed)
 */
import { computed, DestroyRef, inject, Injectable } from '@angular/core';
import { catchError, map, Observable, of, tap } from 'rxjs';
import { HttpStatus } from '../../domain/constants/http-status.constants';
import { defaultModelProblem } from '../../domain/helpers/default-model-readiness.helper';
import { providerAddRequest } from '../../domain/helpers/provider-add-request.helper';
import { providerUpdateRequest } from '../../domain/helpers/provider-update-request.helper';
import { errorKeyFor } from '../../domain/helpers/error-key.helper';
import { statusOf } from '../shared/http-status.helper';
import { AddLlmModelRequest } from '../../domain/models/llm/add-llm-model-request.interface';
import { LlmModel } from '../../domain/models/llm/llm-model.interface';
import { LlmProvider } from '../../domain/models/llm/llm-provider.interface';
import { ProviderAddForm } from '../../domain/models/llm/provider-add-form.interface';
import { ProviderForm } from '../../domain/models/llm/provider-form.interface';
import { DistillSettings } from '../../domain/models/settings/distill-settings.interface';
import { UpdateDistillSettingsRequest } from '../../domain/models/settings/update-distill-settings-request.interface';
import { DataLlmSettingsService } from '../../infrastructure/api/data-llm-settings.service';
import { DataSettingsService } from '../../infrastructure/api/data-settings.service';
import {
  MODEL_ADD_ERROR_KEYS,
  MODEL_DEFAULT_ERROR_KEYS,
  MODEL_DELETE_ERROR_KEYS,
  PROVIDER_ADD_ERROR_KEYS,
  PROVIDER_DELETE_ERROR_KEYS,
  PROVIDER_UPDATE_ERROR_KEYS,
  SETTINGS_UPDATE_ERROR_KEYS,
} from './ai-settings-error-keys.constants';
import { LoadedResource } from '../shared/loaded-resource';
import { RELOAD_AFTER_STATUSES } from '../shared/reload-after-statuses.constants';
import { ProviderSaveOutcome } from './provider-save-outcome.interface';
import { WriteResult } from './write-result.interface';

const outcomeOf = (result: WriteResult): ProviderSaveOutcome =>
  result.sessionEnded ? { saved: false, errorKey: null } : { saved: result.errorKey === null, errorKey: result.errorKey };

@Injectable()
export class AiSettingsPageService {
  private readonly llm = inject(DataLlmSettingsService);
  private readonly settingsApi = inject(DataSettingsService);
  private readonly destroyRef = inject(DestroyRef);

  private readonly providerList = new LoadedResource<readonly LlmProvider[]>(() => this.llm.providers(), [], this.destroyRef);
  private readonly modelList = new LoadedResource<readonly LlmModel[]>(() => this.llm.models(), [], this.destroyRef);
  private readonly settingsValue = new LoadedResource<DistillSettings | null>(() => this.settingsApi.get(), null, this.destroyRef);

  readonly providers = this.providerList.value;
  readonly models = this.modelList.value;
  readonly settings = this.settingsValue.value;
  readonly loading = computed(() => this.providerList.loading() || this.modelList.loading() || this.settingsValue.loading());
  readonly loadErrorKey = computed(
    () => this.providerList.errorKey() ?? this.modelList.errorKey() ?? this.settingsValue.errorKey(),
  );
  readonly defaultModelProblem = computed(() => {
    const known =
      this.providerList.answered() && this.modelList.answered() && this.providerList.errorKey() === null && this.modelList.errorKey() === null;
    return known ? defaultModelProblem(this.providers(), this.models()) : null;
  });

  load(): void {
    this.providerList.load();
    this.modelList.load();
    this.settingsValue.load();
  }

  saveProvider(provider: LlmProvider, form: ProviderForm): Observable<ProviderSaveOutcome> {
    return this.attempt(
      this.llm.updateProvider(provider.providerId, providerUpdateRequest(provider, form)),
      PROVIDER_UPDATE_ERROR_KEYS,
      () => this.reloadProvidersAndModels(),
    ).pipe(map(outcomeOf));
  }

  addProvider(form: ProviderAddForm): Observable<ProviderSaveOutcome> {
    return this.attempt(this.llm.addProvider(providerAddRequest(form)), PROVIDER_ADD_ERROR_KEYS, () =>
      this.reloadProvidersAndModels(),
    ).pipe(map(outcomeOf));
  }

  deleteProvider(providerId: string): Observable<string | null> {
    return this.write(this.llm.deleteProvider(providerId), PROVIDER_DELETE_ERROR_KEYS, () => this.reloadProvidersAndModels());
  }

  addModel(request: AddLlmModelRequest): Observable<string | null> {
    return this.write(this.llm.addModel(request), MODEL_ADD_ERROR_KEYS, () => this.modelList.load());
  }

  setDefaultModel(modelId: string): Observable<string | null> {
    return this.write(this.llm.setDefaultModel(modelId), MODEL_DEFAULT_ERROR_KEYS, () => this.modelList.load());
  }

  deleteModel(modelId: string): Observable<string | null> {
    return this.write(this.llm.deleteModel(modelId), MODEL_DELETE_ERROR_KEYS, () => this.modelList.load());
  }

  saveSettings(request: UpdateDistillSettingsRequest): Observable<string | null> {
    return this.write(this.settingsApi.update(request), SETTINGS_UPDATE_ERROR_KEYS, () => this.settingsValue.load());
  }

  private reloadProvidersAndModels(): void {
    this.providerList.load();
    this.modelList.load();
  }

  private write(
    call: Observable<void>,
    errorKeys: Readonly<Partial<Record<number, string>>>,
    reload: () => void,
  ): Observable<string | null> {
    return this.attempt(call, errorKeys, reload).pipe(map((result) => result.errorKey));
  }

  private attempt(
    call: Observable<void>,
    errorKeys: Readonly<Partial<Record<number, string>>>,
    reload: () => void,
  ): Observable<WriteResult> {
    return call.pipe(
      tap(() => reload()),
      map((): WriteResult => ({ errorKey: null, sessionEnded: false })),
      catchError((error: unknown) => {
        const status = statusOf(error);
        if (RELOAD_AFTER_STATUSES.includes(status)) {
          reload();
        }
        return of<WriteResult>({ errorKey: errorKeyFor(status, errorKeys), sessionEnded: status === HttpStatus.UNAUTHORIZED });
      }),
    );
  }
}
