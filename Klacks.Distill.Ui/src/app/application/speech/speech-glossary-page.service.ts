// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Data flow of the card "Namensliste" of the section "Sprache": the built-in names (read only) and the own entries of the name
 * list that corrects names after the speech recognition. add, update and remove send one write each and return whether it worked,
 * or the i18n keys of the refusal (per field for a 400, the limit for a 409, "no longer exists" for a 404), or that the session
 * ended (no text then). A write that worked reloads the list, and so does a 404, so a stale entry disappears; any other refusal
 * reloads nothing. Provided by the card, so the data ends with it.
 * @param glossary - The built-in and the own entries; null before the first answer
 * @param loading - True while the list loads
 * @param errorKey - i18n key of the error text of the last load; null when it worked
 * @param request - The name and its mishearings
 * @param id - The id of an own entry
 */
import { HttpErrorResponse } from '@angular/common/http';
import { DestroyRef, inject, Injectable } from '@angular/core';
import { catchError, map, Observable, of, tap } from 'rxjs';
import { HttpStatus } from '../../domain/constants/http-status.constants';
import { SPEECH_GLOSSARY_WRITE_OK, speechGlossaryFailure } from '../../domain/helpers/speech-glossary-failure.helper';
import { SpeechGlossary } from '../../domain/models/speech/speech-glossary.interface';
import { SpeechGlossaryEntryRequest } from '../../domain/models/speech/speech-glossary-entry-request.interface';
import { SpeechGlossaryWriteResult } from '../../domain/models/speech/speech-glossary-write-result.interface';
import { DataSpeechGlossaryService } from '../../infrastructure/api/data-speech-glossary.service';
import { statusOf } from '../shared/http-status.helper';
import { LoadedResource } from '../shared/loaded-resource';

@Injectable()
export class SpeechGlossaryPageService {
  private readonly api = inject(DataSpeechGlossaryService);
  private readonly destroyRef = inject(DestroyRef);

  private readonly resource = new LoadedResource<SpeechGlossary | null>(() => this.api.list(), null, this.destroyRef);

  readonly glossary = this.resource.value;
  readonly loading = this.resource.loading;
  readonly errorKey = this.resource.errorKey;

  load(): void {
    this.resource.load();
  }

  add(request: SpeechGlossaryEntryRequest): Observable<SpeechGlossaryWriteResult> {
    return this.write(this.api.add(request));
  }

  update(id: string, request: SpeechGlossaryEntryRequest): Observable<SpeechGlossaryWriteResult> {
    return this.write(this.api.update(id, request));
  }

  remove(id: string): Observable<SpeechGlossaryWriteResult> {
    return this.write(this.api.remove(id));
  }

  private write(request: Observable<unknown>): Observable<SpeechGlossaryWriteResult> {
    return request.pipe(
      tap(() => this.load()),
      map(() => SPEECH_GLOSSARY_WRITE_OK),
      catchError((error: unknown) => {
        const status = statusOf(error);
        if (status === HttpStatus.NOT_FOUND) this.load();
        return of(speechGlossaryFailure(status, error instanceof HttpErrorResponse ? error.error : null));
      }),
    );
  }
}
