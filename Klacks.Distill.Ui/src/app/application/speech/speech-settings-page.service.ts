// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Data flow of the section "Sprache" of the settings page: the stored speech settings (engine, address of Klacks.Stt, whether a
 * key is stored; never the key) and the state of the service from the status route. Each loads on its own, so one failure does not
 * hide the other; a failure becomes an i18n key, a 401 gives none (the sign-in page takes over). save returns whether it worked, or
 * the i18n key of the refusal (read from the status and the field the API names), or that the session ended (no text then); a
 * save that worked reloads both and tells the voice card (SpeechSettingsRevisionService), a refused one reloads nothing. The key typed by the owner only passes through save into the
 * request body; it is never stored here. Provided by the section component, so everything ends with the section.
 * @param settings - The stored settings; null before the first answer
 * @param settingsLoading - True while the settings load
 * @param settingsErrorKey - i18n key of the error text of the last load of the settings; null when it worked
 * @param status - The state of the speech recognition; null before the first answer
 * @param statusLoading - True while the state is asked (the service answers within five seconds)
 * @param statusErrorKey - i18n key of the error text of the last status request; null when it worked
 * @param request - The body of the save
 */
import { HttpErrorResponse } from '@angular/common/http';
import { DestroyRef, inject, Injectable } from '@angular/core';
import { catchError, map, Observable, of, tap } from 'rxjs';
import { HttpStatus } from '../../domain/constants/http-status.constants';
import { speechSaveErrorKey } from '../../domain/helpers/speech-save-error-key.helper';
import { SpeechSettings } from '../../domain/models/speech/speech-settings.interface';
import { SpeechStatus } from '../../domain/models/speech/speech-status.interface';
import { UpdateSpeechSettingsRequest } from '../../domain/models/speech/update-speech-settings-request.interface';
import { DataSpeechService } from '../../infrastructure/api/data-speech.service';
import { statusOf } from '../shared/http-status.helper';
import { LoadedResource } from '../shared/loaded-resource';
import { SpeechSettingsRevisionService } from './speech-settings-revision.service';
import { WriteResult } from '../shared/write-result.interface';

@Injectable()
export class SpeechSettingsPageService {
  private readonly api = inject(DataSpeechService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly revision = inject(SpeechSettingsRevisionService);

  private readonly settingsResource = new LoadedResource<SpeechSettings | null>(() => this.api.settings(), null, this.destroyRef);
  private readonly statusResource = new LoadedResource<SpeechStatus | null>(() => this.api.status(), null, this.destroyRef);

  readonly settings = this.settingsResource.value;
  readonly settingsLoading = this.settingsResource.loading;
  readonly settingsErrorKey = this.settingsResource.errorKey;
  readonly status = this.statusResource.value;
  readonly statusLoading = this.statusResource.loading;
  readonly statusErrorKey = this.statusResource.errorKey;

  load(): void {
    this.settingsResource.load();
    this.statusResource.load();
  }

  loadStatus(): void {
    this.statusResource.load();
  }

  save(request: UpdateSpeechSettingsRequest): Observable<WriteResult> {
    return this.api.updateSettings(request).pipe(
      tap(() => {
        this.load();
        this.revision.changed();
      }),
      map((): WriteResult => ({ errorKey: null, sessionEnded: false })),
      catchError((error: unknown) => {
        const status = statusOf(error);
        return of<WriteResult>({
          errorKey: speechSaveErrorKey(status, error instanceof HttpErrorResponse ? error.error : null),
          sessionEnded: status === HttpStatus.UNAUTHORIZED,
        });
      }),
    );
  }
}
