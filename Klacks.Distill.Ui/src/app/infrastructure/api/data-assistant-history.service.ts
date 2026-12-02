// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the running thread of the assistant: read it (at most 500 messages of the last 30 days, oldest first, in plain
 * text) and delete all of it.
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiRoutes } from '../../domain/constants/api-routes.constants';
import { AssistantHistoryItem } from '../../domain/models/assistant/assistant-history-item.interface';

@Injectable({ providedIn: 'root' })
export class DataAssistantHistoryService {
  private readonly http = inject(HttpClient);

  list(): Observable<AssistantHistoryItem[]> {
    return this.http.get<AssistantHistoryItem[]>(ApiRoutes.ASSISTANT_HISTORY);
  }

  clear(): Observable<void> {
    return this.http.delete<void>(ApiRoutes.ASSISTANT_HISTORY);
  }
}
