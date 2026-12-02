// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Data flow of the card "Automatisch abrufen" of the settings page: the schedule of the automatic reading (switch, interval, whether
 * the server configuration switches it off) and the pipeline status for the line with the last and the next pass. Each loads on its
 * own, so one failure does not hide the other; a failure becomes an i18n key, a 401 gives none (the sign-in page takes over). save
 * returns the i18n key of the refusal, or that the session ended; a save that worked reloads both, a refused one reloads nothing.
 * Provided by the card, so the data ends with it.
 * @param settings - The stored schedule; null before the first answer
 * @param settingsErrorKey - i18n key of the error text of the last load of the schedule; null when it worked
 * @param status - The pipeline status; null before the first answer
 * @param nextPass - Milliseconds since the epoch when the next automatic pass is about due; null when unknown
 * @param request - The body of the save
 */
import { DestroyRef, computed, inject, Injectable } from '@angular/core';
import { catchError, map, Observable, of, tap } from 'rxjs';
import { HttpStatus } from '../../domain/constants/http-status.constants';
import { errorKeyFor } from '../../domain/helpers/error-key.helper';
import { nextPassMs } from '../../domain/helpers/next-pass.helper';
import { PipelineStatus } from '../../domain/models/pipeline/pipeline-status.interface';
import { PollingSettings } from '../../domain/models/settings/polling-settings.interface';
import { UpdatePollingSettingsRequest } from '../../domain/models/settings/update-polling-settings-request.interface';
import { DataPipelineService } from '../../infrastructure/api/data-pipeline.service';
import { DataSettingsService } from '../../infrastructure/api/data-settings.service';
import { statusOf } from '../shared/http-status.helper';
import { LoadedResource } from '../shared/loaded-resource';
import { WriteResult } from '../shared/write-result.interface';
import { POLLING_UPDATE_ERROR_KEYS } from './ai-settings-error-keys.constants';

@Injectable()
export class PollingSettingsPageService {
  private readonly settingsApi = inject(DataSettingsService);
  private readonly pipelineApi = inject(DataPipelineService);
  private readonly destroyRef = inject(DestroyRef);

  private readonly settingsResource = new LoadedResource<PollingSettings | null>(() => this.settingsApi.polling(), null, this.destroyRef);
  private readonly statusResource = new LoadedResource<PipelineStatus | null>(() => this.pipelineApi.status(), null, this.destroyRef);

  readonly settings = this.settingsResource.value;
  readonly settingsErrorKey = this.settingsResource.errorKey;
  readonly status = this.statusResource.value;
  readonly nextPass = computed(() => {
    const status = this.status();
    return status === null ? null : nextPassMs(status);
  });

  load(): void {
    this.settingsResource.load();
    this.statusResource.load();
  }

  save(request: UpdatePollingSettingsRequest): Observable<WriteResult> {
    return this.settingsApi.updatePolling(request).pipe(
      tap(() => this.load()),
      map((): WriteResult => ({ errorKey: null, sessionEnded: false })),
      catchError((error: unknown) => {
        const status = statusOf(error);
        return of<WriteResult>({
          errorKey: errorKeyFor(status, POLLING_UPDATE_ERROR_KEYS),
          sessionEnded: status === HttpStatus.UNAUTHORIZED,
        });
      }),
    );
  }
}
