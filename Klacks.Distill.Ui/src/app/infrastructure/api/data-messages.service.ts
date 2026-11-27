// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the stored bulk mail (optionally only "important, waiting") and of the messages Distill gave up on;
 * both newest first, paged, optionally narrowed by a search text (sent trimmed and only when it is not blank).
 */
import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiRoutes } from '../../domain/constants/api-routes.constants';
import { BulkListQuery } from '../../domain/models/messages/bulk-list-query.interface';
import { BulkMessageItem } from '../../domain/models/messages/bulk-message-item.interface';
import { FailedMessageItem } from '../../domain/models/messages/failed-message-item.interface';
import { PagedList } from '../../domain/models/shared/paged-list.interface';
import { withSearch } from './search-params.helper';

@Injectable({ providedIn: 'root' })
export class DataMessagesService {
  private readonly http = inject(HttpClient);

  bulk(query: BulkListQuery): Observable<PagedList<BulkMessageItem>> {
    const params = new HttpParams().set('waitingOnly', query.waitingOnly).set('page', query.page).set('pageSize', query.pageSize);
    return this.http.get<PagedList<BulkMessageItem>>(ApiRoutes.MESSAGES_BULK, { params: withSearch(params, query.search) });
  }

  failed(page: number, pageSize: number, search?: string): Observable<PagedList<FailedMessageItem>> {
    const params = new HttpParams().set('page', page).set('pageSize', pageSize);
    return this.http.get<PagedList<FailedMessageItem>>(ApiRoutes.MESSAGES_FAILED, { params: withSearch(params, search) });
  }
}
