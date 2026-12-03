// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the start greeting: one POST that answers the greeting of the day (200), or nothing when the owner switched
 * the greeting off (204, an empty answer, null here). There is no retry: the call can use the model and is paid for once.
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiRoutes } from '../../domain/constants/api-routes.constants';
import { StartGreetingAnswer } from '../../domain/models/assistant/start-greeting-answer.interface';
import { StartGreetingRequest } from '../../domain/models/assistant/start-greeting-request.interface';

@Injectable({ providedIn: 'root' })
export class DataStartGreetingService {
  private readonly http = inject(HttpClient);

  welcome(request: StartGreetingRequest): Observable<StartGreetingAnswer | null> {
    return this.http.post<StartGreetingAnswer | null>(ApiRoutes.ASSISTANT_WELCOME, request);
  }
}
