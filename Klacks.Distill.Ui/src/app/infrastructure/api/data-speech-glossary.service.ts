// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the name list of the speech recognition: read the built-in and the own entries, add an entry, change one and
 * delete one. Every write is sent once, with no retry; the request-guard header comes from the interceptor.
 * @param body - The name and its mishearings
 * @param id - The id of an own entry
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiRoutes } from '../../domain/constants/api-routes.constants';
import { SpeechGlossary } from '../../domain/models/speech/speech-glossary.interface';
import { SpeechGlossaryEntry } from '../../domain/models/speech/speech-glossary-entry.interface';
import { SpeechGlossaryEntryRequest } from '../../domain/models/speech/speech-glossary-entry-request.interface';

@Injectable({ providedIn: 'root' })
export class DataSpeechGlossaryService {
  private readonly http = inject(HttpClient);

  list(): Observable<SpeechGlossary> {
    return this.http.get<SpeechGlossary>(ApiRoutes.SPEECH_GLOSSARY);
  }

  add(body: SpeechGlossaryEntryRequest): Observable<SpeechGlossaryEntry> {
    return this.http.post<SpeechGlossaryEntry>(ApiRoutes.SPEECH_GLOSSARY, body);
  }

  update(id: string, body: SpeechGlossaryEntryRequest): Observable<void> {
    return this.http.put<void>(`${ApiRoutes.SPEECH_GLOSSARY}/${encodeURIComponent(id)}`, body);
  }

  remove(id: string): Observable<void> {
    return this.http.delete<void>(`${ApiRoutes.SPEECH_GLOSSARY}/${encodeURIComponent(id)}`);
  }
}
