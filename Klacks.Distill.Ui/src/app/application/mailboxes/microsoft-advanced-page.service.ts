// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Data flow of the block "Erweitert" below the accounts card: the state of the built-in Microsoft sign-in and the two writes (an
 * own application id, back to the standard). A failed load becomes an i18n key, a 401 gives none (the sign-in page takes over);
 * the last good value stays. A write returns the i18n key of a refusal (400: the id is not valid) or that the session ended, and
 * reloads the state when it worked. Provided by the block, so the data ends with it.
 * @param settings - The state; null before the first answer
 * @param loadErrorKey - i18n key of the error of the last load; null when it worked
 */
import { DestroyRef, inject, Injectable } from '@angular/core';
import { catchError, map, Observable, of, tap } from 'rxjs';
import { HttpStatus } from '../../domain/constants/http-status.constants';
import { MICROSOFT_ADVANCED_KEYS } from '../../domain/constants/microsoft-advanced.constants';
import { errorKeyFor } from '../../domain/helpers/error-key.helper';
import { MicrosoftSignInSettings } from '../../domain/models/microsoft/microsoft-sign-in-settings.interface';
import { DataMicrosoftSignInSettingsService } from '../../infrastructure/api/data-microsoft-sign-in-settings.service';
import { statusOf } from '../shared/http-status.helper';
import { LoadedResource } from '../shared/loaded-resource';
import { WriteResult } from '../shared/write-result.interface';

const WRITTEN: WriteResult = { errorKey: null, sessionEnded: false };
const SESSION_ENDED: WriteResult = { errorKey: null, sessionEnded: true };
const KEYS_BY_STATUS: Readonly<Partial<Record<number, string>>> = { [HttpStatus.BAD_REQUEST]: MICROSOFT_ADVANCED_KEYS.invalid };

@Injectable()
export class MicrosoftAdvancedPageService {
  private readonly api = inject(DataMicrosoftSignInSettingsService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly resource = new LoadedResource<MicrosoftSignInSettings | null>(() => this.api.get(), null, this.destroyRef);

  readonly settings = this.resource.value;
  readonly loadErrorKey = this.resource.errorKey;

  load(): void {
    this.resource.load();
  }

  save(clientId: string): Observable<WriteResult> {
    return this.written(this.api.set(clientId));
  }

  reset(): Observable<WriteResult> {
    return this.written(this.api.reset());
  }

  private written(request: Observable<void>): Observable<WriteResult> {
    return request.pipe(
      tap(() => this.resource.load()),
      map((): WriteResult => WRITTEN),
      catchError((error: unknown) => of(this.refused(statusOf(error)))),
    );
  }

  private refused(status: number): WriteResult {
    return status === HttpStatus.UNAUTHORIZED ? SESSION_ENDED : { errorKey: errorKeyFor(status, KEYS_BY_STATUS), sessionEnded: false };
  }
}
