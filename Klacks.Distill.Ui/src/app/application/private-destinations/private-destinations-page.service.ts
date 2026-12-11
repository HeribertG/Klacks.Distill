// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Data flow of the card "Freigegebene private Ziele" of the section "Konten": the list of the addresses and networks in private
 * networks that Distill on a server may connect to, with the mode of the installation and whether the IT of the company locked
 * the list. resolve asks what a text (an address, a network or a server name) leads to and hands the candidates to the caller;
 * it changes nothing and reloads nothing. approve, update and remove send one write each and return whether it worked, or the
 * i18n keys of the refusal (per field for a 400, the full list or the local mode for a 409, the lock of the IT for a 403, "no
 * longer exists" for a 404), or that the session ended (no text then). A write that worked reloads the list, and so do a 404 (a
 * stale entry disappears), the lock of the IT and the local mode (the card turns read only or shows its note); any other refusal
 * reloads nothing. Provided by the card, so the data ends with it.
 * @param destinations - The list with its mode and lock; null before the first answer
 * @param loading - True while the list loads
 * @param errorKey - i18n key of the error text of the last load; null when it worked
 * @param destination - The text to look up
 * @param request - The address or network to approve with its port and note, or the new port and note of an entry
 * @param id - The id of an entry
 */
import { HttpErrorResponse } from '@angular/common/http';
import { DestroyRef, inject, Injectable } from '@angular/core';
import { catchError, map, Observable, of, tap } from 'rxjs';
import { PrivateDestinationsErrorKeys } from '../../domain/constants/private-destinations-error-keys.constants';
import { PRIVATE_DESTINATION_WRITE_OK, privateDestinationsFailure } from '../../domain/helpers/private-destinations-failure.helper';
import { PrivateDestinationAddRequest } from '../../domain/models/private-destinations/private-destination-add-request.interface';
import { PrivateDestinationResolveResult } from '../../domain/models/private-destinations/private-destination-resolve-result.interface';
import { PrivateDestinationUpdateRequest } from '../../domain/models/private-destinations/private-destination-update-request.interface';
import { PrivateDestinationWriteResult } from '../../domain/models/private-destinations/private-destination-write-result.interface';
import { PrivateDestinations } from '../../domain/models/private-destinations/private-destinations.interface';
import { DataPrivateDestinationsService } from '../../infrastructure/api/data-private-destinations.service';
import { statusOf } from '../shared/http-status.helper';
import { LoadedResource } from '../shared/loaded-resource';

const RELOADING_ERROR_KEYS: ReadonlySet<string> = new Set([
  PrivateDestinationsErrorKeys.NOT_FOUND,
  PrivateDestinationsErrorKeys.LOCKED,
  PrivateDestinationsErrorKeys.LOCAL_MODE,
]);

@Injectable()
export class PrivateDestinationsPageService {
  private readonly api = inject(DataPrivateDestinationsService);
  private readonly destroyRef = inject(DestroyRef);

  private readonly resource = new LoadedResource<PrivateDestinations | null>(() => this.api.list(), null, this.destroyRef);

  readonly destinations = this.resource.value;
  readonly loading = this.resource.loading;
  readonly errorKey = this.resource.errorKey;

  load(): void {
    this.resource.load();
  }

  resolve(destination: string): Observable<PrivateDestinationResolveResult> {
    return this.api.resolve({ destination }).pipe(
      map((answer): PrivateDestinationResolveResult => ({ ...PRIVATE_DESTINATION_WRITE_OK, candidates: answer.candidates })),
      catchError((error: unknown) => of<PrivateDestinationResolveResult>({ ...this.refused(error), candidates: null })),
    );
  }

  approve(request: PrivateDestinationAddRequest): Observable<PrivateDestinationWriteResult> {
    return this.write(this.api.add(request));
  }

  update(id: string, request: PrivateDestinationUpdateRequest): Observable<PrivateDestinationWriteResult> {
    return this.write(this.api.update(id, request));
  }

  remove(id: string): Observable<PrivateDestinationWriteResult> {
    return this.write(this.api.remove(id));
  }

  private write(request: Observable<unknown>): Observable<PrivateDestinationWriteResult> {
    return request.pipe(
      tap(() => this.load()),
      map(() => PRIVATE_DESTINATION_WRITE_OK),
      catchError((error: unknown) => {
        const result = this.refused(error);
        if (result.errorKey !== null && RELOADING_ERROR_KEYS.has(result.errorKey)) this.load();
        return of(result);
      }),
    );
  }

  private refused(error: unknown): PrivateDestinationWriteResult {
    return privateDestinationsFailure(statusOf(error), error instanceof HttpErrorResponse ? error.error : null);
  }
}
