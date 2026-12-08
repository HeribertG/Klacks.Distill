// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Data flow of the section "KI" of the settings page: the providers, the models and the general settings. Each list loads on its
 * own, so one failing list does not hide the others. A provider change the IT lock refused (403 "providerSettingsLocked") gives
 * the text of the lock. Every write returns null when it worked, else the i18n key of the
 * error text; it reloads what it changed (a 404 or 409 also reloads, because the list the owner saw is out of date). Saving
 * or adding a provider returns an outcome instead: saved, or the i18n key, or neither when the session ended (401, the
 * sign-in page takes over and says nothing). Adding or deleting a provider reloads the providers and the models, because the
 * models of a provider go with it. A refused provider request (400) is told apart by the field the API names. Discovering
 * gives the providers that are not stored yet and, when the owner asked for it, what became of the one web search (a 409 means
 * another search or a model update runs); importing creates the chosen ones one after the other (switched off, no
 * key), goes on after a refusal of one, stops at a 401 and when the API gives no answer (the rest is reported as skipped, with
 * no request), and reloads the providers and the models once at the end (also when the dialog that asked is gone), if at least
 * one was created.
 * Switching a model on or off by hand (a 404 or 409 reloads the models too) and the model update: one POST that answers when the
 * update is done, so it can take minutes; it is sent once, without a retry and with no timeout of its own, and only one runs at
 * a time (a second call while one runs sends nothing). When the update answered, the models and the log of the updates are
 * loaded again; so they are after every failure except 401 (the session ended) and 409 (an update already runs, nothing
 * changed), because the server may have stored models although the answer never arrived (no answer, 5xx, a proxy timeout).
 * The update of one provider (syncProviderModels, which the provider card starts right after a key was saved) works the same
 * way and shares the one-at-a-time rule, but while an update runs it gives the text "an update already runs" instead of nothing,
 * so the owner learns why the models of the new key did not come.
 * A failure gives the i18n key. The log of the updates loads on its own, when the page asks for it, and its failure does not
 * count as a failure of the three lists. Whether the IT locked the AI providers (a company server) loads on its own as well, when
 * the page asks for it; a failed load counts as not locked in the UI only (the API still refuses every provider change).
 * The API key typed for a provider only passes through saveProvider and addProvider into the request body; it is never
 * stored here.
 * Provided by the page component, so everything ends with the page.
 * @param providers - The AI providers, without keys (only whether a key is stored)
 * @param models - The configured models
 * @param settings - The effective settings with today's token use; null before the first answer
 * @param syncLog - The newest rows of the log of the model update, newest first
 * @param syncLogLoading - True while the log loads
 * @param syncLogErrorKey - i18n key of the error text of the last load of the log; null when it worked
 * @param syncLogAnswered - True once the log was loaded successfully
 * @param modelSyncRunning - True while a model update runs
 * @param providerSettingsLocked - True when the IT locked the AI providers: they can be read but not added, discovered, changed
 * or deleted
 * @param loading - True while any of the three lists loads
 * @param loadErrorKey - i18n key of the first list that failed to load; null when none failed
 * @param defaultModelProblem - Why the default model cannot write notes; null when it can or while providers or models are
 * not known (not loaded yet, or their last read failed)
 */
import { computed, DestroyRef, inject, Injectable, signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { catchError, concatMap, defer, EMPTY, finalize, from, map, Observable, of, takeWhile, tap } from 'rxjs';
import { AiSettingsLimits } from '../../domain/constants/ai-settings-limits.constants';
import { HttpStatus } from '../../domain/constants/http-status.constants';
import { defaultModelProblem } from '../../domain/helpers/default-model-readiness.helper';
import { providerAddRequest } from '../../domain/helpers/provider-add-request.helper';
import { providerCandidateRequest } from '../../domain/helpers/provider-candidate-request.helper';
import { providerFieldErrorKey } from '../../domain/helpers/provider-field-error-key.helper';
import { providerLockErrorKey } from '../../domain/helpers/provider-lock-error-key.helper';
import { providerUpdateRequest } from '../../domain/helpers/provider-update-request.helper';
import { errorKeyFor } from '../../domain/helpers/error-key.helper';
import { statusOf } from '../shared/http-status.helper';
import { AddLlmModelRequest } from '../../domain/models/llm/add-llm-model-request.interface';
import { LlmAdministration } from '../../domain/models/llm/llm-administration.interface';
import { LlmModel } from '../../domain/models/llm/llm-model.interface';
import { LlmProvider } from '../../domain/models/llm/llm-provider.interface';
import { ModelSyncLogEntry } from '../../domain/models/llm/model-sync-log-entry.interface';
import { ModelSyncResult } from '../../domain/models/llm/model-sync-result.interface';
import { ProviderCandidate } from '../../domain/models/llm/provider-candidate.interface';
import { ProviderAddForm } from '../../domain/models/llm/provider-add-form.interface';
import { ProviderForm } from '../../domain/models/llm/provider-form.interface';
import { WebSearchAvailability } from '../../domain/models/llm/web-search-availability.type';
import { DistillSettings } from '../../domain/models/settings/distill-settings.interface';
import { UpdateDistillSettingsRequest } from '../../domain/models/settings/update-distill-settings-request.interface';
import { DataLlmSettingsService } from '../../infrastructure/api/data-llm-settings.service';
import { DataSettingsService } from '../../infrastructure/api/data-settings.service';
import {
  MODEL_ADD_ERROR_KEYS,
  MODEL_DEFAULT_ERROR_KEYS,
  MODEL_DELETE_ERROR_KEYS,
  MODEL_ENABLED_ERROR_KEYS,
  MODEL_SYNC_ERROR_KEYS,
  PROVIDER_ADD_ERROR_KEYS,
  PROVIDER_DELETE_ERROR_KEYS,
  PROVIDER_DISCOVER_ERROR_KEYS,
  PROVIDER_UPDATE_ERROR_KEYS,
  SETTINGS_UPDATE_ERROR_KEYS,
} from './ai-settings-error-keys.constants';
import { LoadedResource } from '../shared/loaded-resource';
import { RELOAD_AFTER_STATUSES } from '../shared/reload-after-statuses.constants';
import { WriteResult } from '../shared/write-result.interface';
import { CandidateImportResult } from './candidate-import-result.interface';
import { CandidateImportStatus } from './candidate-import-status.type';
import { ModelSyncOutcome } from './model-sync-outcome.interface';
import { ProviderDiscoveryOutcome } from './provider-discovery-outcome.interface';
import { ProviderSaveOutcome } from './provider-save-outcome.interface';

const NO_WEB_SEARCH: WebSearchAvailability = 'NotAvailable';

const outcomeOf = (result: WriteResult): ProviderSaveOutcome =>
  result.sessionEnded ? { saved: false, errorKey: null } : { saved: result.errorKey === null, errorKey: result.errorKey };

const importResultOf = (candidate: ProviderCandidate, status: CandidateImportStatus): CandidateImportResult => ({
  providerId: candidate.providerId,
  providerName: candidate.providerName,
  status,
  errorKey: null,
  sessionEnded: false,
  apiUnreachable: false,
});

const lockErrorKey = (error: unknown, status: number): string | null =>
  providerLockErrorKey(status, error instanceof HttpErrorResponse ? error.error : null);

@Injectable()
export class AiSettingsPageService {
  private readonly llm = inject(DataLlmSettingsService);
  private readonly settingsApi = inject(DataSettingsService);
  private readonly destroyRef = inject(DestroyRef);

  private readonly providerList = new LoadedResource<readonly LlmProvider[]>(() => this.llm.providers(), [], this.destroyRef);
  private readonly modelList = new LoadedResource<readonly LlmModel[]>(() => this.llm.models(), [], this.destroyRef);
  private readonly settingsValue = new LoadedResource<DistillSettings | null>(() => this.settingsApi.get(), null, this.destroyRef);
  private readonly syncLogList = new LoadedResource<readonly ModelSyncLogEntry[]>(
    () => this.llm.syncLog(AiSettingsLimits.SYNC_LOG_LIMIT),
    [],
    this.destroyRef,
  );
  private readonly administrationValue = new LoadedResource<LlmAdministration | null>(
    () => this.llm.administration(),
    null,
    this.destroyRef,
  );
  private readonly syncRunning = signal(false);

  readonly providers = this.providerList.value;
  readonly models = this.modelList.value;
  readonly settings = this.settingsValue.value;
  readonly syncLog = this.syncLogList.value;
  readonly syncLogLoading = this.syncLogList.loading;
  readonly syncLogErrorKey = this.syncLogList.errorKey;
  readonly syncLogAnswered = this.syncLogList.answered;
  readonly modelSyncRunning = this.syncRunning.asReadonly();
  readonly providerSettingsLocked = computed(() => this.administrationValue.value()?.providerSettingsLocked === true);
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

  loadSyncLog(): void {
    this.syncLogList.load();
  }

  loadAdministration(): void {
    this.administrationValue.load();
  }

  saveProvider(provider: LlmProvider, form: ProviderForm): Observable<ProviderSaveOutcome> {
    return this.attemptRefined(
      this.llm.updateProvider(provider.providerId, providerUpdateRequest(provider, form)),
      PROVIDER_UPDATE_ERROR_KEYS,
      () => this.reloadProvidersAndModels(),
    ).pipe(map(outcomeOf));
  }

  addProvider(form: ProviderAddForm): Observable<ProviderSaveOutcome> {
    return this.attemptRefined(
      this.llm.addProvider(providerAddRequest(form)),
      PROVIDER_ADD_ERROR_KEYS,
      () => this.reloadProvidersAndModels(),
    ).pipe(map(outcomeOf));
  }

  discoverProviders(webSearch = false): Observable<ProviderDiscoveryOutcome> {
    return this.llm.discoverProviders(webSearch).pipe(
      map((discovery): ProviderDiscoveryOutcome => ({ ...discovery, errorKey: null, sessionEnded: false })),
      catchError((error: unknown) => {
        const status = statusOf(error);
        const sessionEnded = status === HttpStatus.UNAUTHORIZED;
        return of<ProviderDiscoveryOutcome>({
          candidates: [],
          webSearch: NO_WEB_SEARCH,
          errorKey: sessionEnded ? null : (lockErrorKey(error, status) ?? errorKeyFor(status, PROVIDER_DISCOVER_ERROR_KEYS)),
          sessionEnded,
        });
      }),
    );
  }

  importProviders(candidates: readonly ProviderCandidate[]): Observable<CandidateImportResult> {
    return defer(() => {
      let created = 0;
      let apiUnreachable = false;
      return from(candidates).pipe(
        concatMap((candidate) => (apiUnreachable ? of(importResultOf(candidate, 'skipped')) : this.importProvider(candidate))),
        tap((result) => {
          if (result.status === 'created') created += 1;
          if (result.apiUnreachable) apiUnreachable = true;
        }),
        takeWhile((result) => !result.sessionEnded, true),
        finalize(() => {
          if (created > 0) this.reloadProvidersAndModels();
        }),
      );
    });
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

  setModelEnabled(modelId: string, isEnabled: boolean): Observable<string | null> {
    return this.write(this.llm.setModelEnabled(modelId, isEnabled), MODEL_ENABLED_ERROR_KEYS, () => this.modelList.load());
  }

  syncModels(): Observable<ModelSyncOutcome> {
    return defer(() => (this.syncRunning() ? EMPTY : this.runSync(this.llm.syncModels())));
  }

  syncProviderModels(providerId: string): Observable<ModelSyncOutcome> {
    return defer(() =>
      this.syncRunning()
        ? of<ModelSyncOutcome>({ result: null, errorKey: errorKeyFor(HttpStatus.CONFLICT, MODEL_SYNC_ERROR_KEYS), sessionEnded: false })
        : this.runSync(this.llm.syncProviderModels(providerId)),
    );
  }

  saveSettings(request: UpdateDistillSettingsRequest): Observable<string | null> {
    return this.write(this.settingsApi.update(request), SETTINGS_UPDATE_ERROR_KEYS, () => this.settingsValue.load());
  }

  private runSync(call: Observable<ModelSyncResult>): Observable<ModelSyncOutcome> {
    return defer(() => {
      this.syncRunning.set(true);
      return call.pipe(
        tap(() => this.reloadModelsAndSyncLog()),
        map((result): ModelSyncOutcome => ({ result, errorKey: null, sessionEnded: false })),
        catchError((error: unknown) => {
          const status = statusOf(error);
          const sessionEnded = status === HttpStatus.UNAUTHORIZED;
          if (!sessionEnded && status !== HttpStatus.CONFLICT) this.reloadModelsAndSyncLog();
          return of<ModelSyncOutcome>({
            result: null,
            errorKey: sessionEnded ? null : errorKeyFor(status, MODEL_SYNC_ERROR_KEYS),
            sessionEnded,
          });
        }),
        finalize(() => this.syncRunning.set(false)),
      );
    });
  }

  private reloadModelsAndSyncLog(): void {
    this.modelList.load();
    this.syncLogList.load();
  }

  private reloadProvidersAndModels(): void {
    this.providerList.load();
    this.modelList.load();
  }

  private importProvider(candidate: ProviderCandidate): Observable<CandidateImportResult> {
    return this.llm.addProvider(providerCandidateRequest(candidate)).pipe(
      map(() => importResultOf(candidate, 'created')),
      catchError((error: unknown) => {
        const status = statusOf(error);
        if (status === HttpStatus.CONFLICT) return of(importResultOf(candidate, 'exists'));
        const sessionEnded = status === HttpStatus.UNAUTHORIZED;
        return of<CandidateImportResult>({
          ...importResultOf(candidate, 'failed'),
          errorKey: sessionEnded ? null : this.refinedErrorKey(error, status, PROVIDER_ADD_ERROR_KEYS),
          sessionEnded,
          apiUnreachable: status === HttpStatus.UNREACHABLE,
        });
      }),
    );
  }

  private refinedErrorKey(error: unknown, status: number, errorKeys: Readonly<Partial<Record<number, string>>>): string {
    const field = status === HttpStatus.BAD_REQUEST && error instanceof HttpErrorResponse ? providerFieldErrorKey(error.error) : null;
    return field ?? lockErrorKey(error, status) ?? errorKeyFor(status, errorKeys);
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
    return this.attemptWith(call, reload, (error, status) => lockErrorKey(error, status) ?? errorKeyFor(status, errorKeys));
  }

  private attemptRefined(
    call: Observable<void>,
    errorKeys: Readonly<Partial<Record<number, string>>>,
    reload: () => void,
  ): Observable<WriteResult> {
    return this.attemptWith(call, reload, (error, status) => this.refinedErrorKey(error, status, errorKeys));
  }

  private attemptWith(
    call: Observable<void>,
    reload: () => void,
    errorKeyOf: (error: unknown, status: number) => string,
  ): Observable<WriteResult> {
    return call.pipe(
      tap(() => reload()),
      map((): WriteResult => ({ errorKey: null, sessionEnded: false })),
      catchError((error: unknown) => {
        const status = statusOf(error);
        if (RELOAD_AFTER_STATUSES.includes(status)) {
          reload();
        }
        return of<WriteResult>({ errorKey: errorKeyOf(error, status), sessionEnded: status === HttpStatus.UNAUTHORIZED });
      }),
    );
  }
}
