// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Data flow of the card "Überblick" of the settings page: the switch of the briefing sentence and the pause after which the briefing
 * is offered. A failure of the load becomes an i18n key, a 401 gives none (the sign-in page takes over). save returns the i18n key of
 * the refusal, or that the session ended; a save that worked reloads, a refused one reloads nothing. Provided by the card, so the
 * data ends with it.
 * @param settings - The stored briefing settings; null before the first answer
 * @param settingsErrorKey - i18n key of the error text of the last load; null when it worked
 * @param request - The body of the save
 */
import { DestroyRef, inject, Injectable } from '@angular/core';
import { catchError, map, Observable, of, tap } from 'rxjs';
import { HttpStatus } from '../../domain/constants/http-status.constants';
import { errorKeyFor } from '../../domain/helpers/error-key.helper';
import { BriefingSettings } from '../../domain/models/settings/briefing-settings.interface';
import { DataBriefingService } from '../../infrastructure/api/data-briefing.service';
import { statusOf } from '../shared/http-status.helper';
import { LoadedResource } from '../shared/loaded-resource';
import { WriteResult } from '../shared/write-result.interface';
import { BRIEFING_UPDATE_ERROR_KEYS } from './ai-settings-error-keys.constants';

@Injectable()
export class BriefingSettingsPageService {
  private readonly api = inject(DataBriefingService);
  private readonly destroyRef = inject(DestroyRef);

  private readonly resource = new LoadedResource<BriefingSettings | null>(() => this.api.settings(), null, this.destroyRef);

  readonly settings = this.resource.value;
  readonly settingsErrorKey = this.resource.errorKey;

  load(): void {
    this.resource.load();
  }

  save(request: BriefingSettings): Observable<WriteResult> {
    return this.api.updateSettings(request).pipe(
      tap(() => this.load()),
      map((): WriteResult => ({ errorKey: null, sessionEnded: false })),
      catchError((error: unknown) => {
        const status = statusOf(error);
        return of<WriteResult>({
          errorKey: errorKeyFor(status, BRIEFING_UPDATE_ERROR_KEYS),
          sessionEnded: status === HttpStatus.UNAUTHORIZED,
        });
      }),
    );
  }
}
