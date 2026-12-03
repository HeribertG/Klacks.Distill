// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the owner's side of the assistant's actions: confirm the open card (the answer is the card as it ended, or null when it
 * has the wrong shape), cancel it, and undo an executed action by its audit entry. None of them involves a model.
 * @param pendingId - The id of the open card
 * @param logId - The id of the audit entry to undo
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { map, Observable } from 'rxjs';
import { ApiRoutes } from '../../domain/constants/api-routes.constants';
import { actionCardOf } from '../../domain/helpers/assistant-action.helper';
import { AssistantActionCard } from '../../domain/models/assistant/assistant-action-card.interface';

const CONFIRM_SEGMENT = '/confirm';
const LOG_SEGMENT = '/log/';
const UNDO_SEGMENT = '/undo';
const PATH_SEPARATOR = '/';

@Injectable({ providedIn: 'root' })
export class DataAssistantActionsService {
  private readonly http = inject(HttpClient);

  confirm(pendingId: string): Observable<AssistantActionCard | null> {
    const route = ApiRoutes.ASSISTANT_ACTIONS + PATH_SEPARATOR + encodeURIComponent(pendingId) + CONFIRM_SEGMENT;
    return this.http.post<unknown>(route, null).pipe(map((answer) => actionCardOf(answer, null)));
  }

  cancel(pendingId: string): Observable<void> {
    return this.http.delete<void>(ApiRoutes.ASSISTANT_ACTIONS + PATH_SEPARATOR + encodeURIComponent(pendingId));
  }

  undo(logId: string): Observable<AssistantActionCard | null> {
    const route = ApiRoutes.ASSISTANT_ACTIONS + LOG_SEGMENT + encodeURIComponent(logId) + UNDO_SEGMENT;
    return this.http.post<unknown>(route, null).pipe(map((answer) => actionCardOf(answer, null)));
  }
}
