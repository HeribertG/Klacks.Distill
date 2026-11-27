// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the notes list (GET /api/notes): filters that are null are not sent, the search text is sent trimmed and only when it is not blank.
 */
import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiRoutes } from '../../domain/constants/api-routes.constants';
import { NoteListFilter } from '../../domain/models/notes/note-list-filter.interface';
import { NoteListItem } from '../../domain/models/notes/note-list-item.interface';
import { PagedList } from '../../domain/models/shared/paged-list.interface';
import { withSearch } from './search-params.helper';

@Injectable({ providedIn: 'root' })
export class DataNotesService {
  private readonly http = inject(HttpClient);

  list(filter: NoteListFilter): Observable<PagedList<NoteListItem>> {
    let params = new HttpParams().set('sort', filter.sort).set('page', filter.page).set('pageSize', filter.pageSize);
    if (filter.minImportance !== null) params = params.set('minImportance', filter.minImportance);
    if (filter.kind !== null) params = params.set('kind', filter.kind);
    if (filter.accountId !== null) params = params.set('accountId', filter.accountId);
    if (filter.hasDeadline !== null) params = params.set('hasDeadline', filter.hasDeadline);
    return this.http.get<PagedList<NoteListItem>>(ApiRoutes.NOTES, { params: withSearch(params, filter.search) });
  }
}
