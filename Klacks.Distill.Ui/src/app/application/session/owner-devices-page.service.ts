// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Data flow of the tile "Signed-in devices" of the profile page: the active sessions of the owner, signing out one of them and
 * signing out everywhere. A failed load becomes an i18n key, a 401 gives none (the sign-in page takes over). Signing out this
 * device or everywhere ends this browser's session too, so the session state is marked signed out; the caller opens the sign-in
 * page. Provided by the tile, so the data ends with it.
 * @param devices - The active sessions, most recently used first
 */
import { DestroyRef, inject, Injectable } from '@angular/core';
import { catchError, map, Observable, of, tap } from 'rxjs';
import { HttpStatus } from '../../domain/constants/http-status.constants';
import { errorKeyFor } from '../../domain/helpers/error-key.helper';
import { OwnerDevice } from '../../domain/models/session/owner-device.interface';
import { DataSessionService } from '../../infrastructure/api/data-session.service';
import { statusOf } from '../shared/http-status.helper';
import { LoadedResource } from '../shared/loaded-resource';
import { WriteResult } from '../shared/write-result.interface';
import { SessionService } from './session.service';

const WRITTEN: WriteResult = { errorKey: null, sessionEnded: false };
const ENDED_HERE: WriteResult = { errorKey: null, sessionEnded: true };
const DEVICE_GONE_KEY = 'profile.devices.error.gone';

@Injectable()
export class OwnerDevicesPageService {
  private readonly api = inject(DataSessionService);
  private readonly session = inject(SessionService);
  private readonly destroyRef = inject(DestroyRef);

  private readonly devicesResource = new LoadedResource<readonly OwnerDevice[]>(() => this.api.devices(), [], this.destroyRef);

  readonly devices = this.devicesResource.value;
  readonly loading = this.devicesResource.loading;
  readonly errorKey = this.devicesResource.errorKey;
  readonly answered = this.devicesResource.answered;

  load(): void {
    this.devicesResource.load();
  }

  signOutDevice(device: OwnerDevice): Observable<WriteResult> {
    return this.api.signOutDevice(device.id).pipe(
      map((): WriteResult => (device.current ? this.endedHere() : WRITTEN)),
      tap((result) => {
        if (!result.sessionEnded) this.devicesResource.load();
      }),
      catchError((error: unknown) => {
        if (statusOf(error) === HttpStatus.NOT_FOUND) this.devicesResource.load();
        return of(this.refused(error));
      }),
    );
  }

  signOutEverywhere(): Observable<WriteResult> {
    return this.api.signOutEverywhere().pipe(
      map((): WriteResult => this.endedHere()),
      catchError((error: unknown) => of(this.refused(error))),
    );
  }

  private endedHere(): WriteResult {
    this.session.markSignedOut();
    return ENDED_HERE;
  }

  private refused(error: unknown): WriteResult {
    const status = statusOf(error);
    if (status === HttpStatus.UNAUTHORIZED) return ENDED_HERE;
    return { errorKey: errorKeyFor(status, { [HttpStatus.NOT_FOUND]: DEVICE_GONE_KEY }), sessionEnded: false };
  }
}
