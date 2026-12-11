// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the notes:
 * - the list (GET /api/notes) in a state tab, sent as the state SteppedBack while the filter "read, moved or deleted" applies;
 * - the counts of the tabs with their list time (GET /api/notes/counts);
 * - the owner's two facts per note (PUT/DELETE …/done and …/kept-open), which answer 204 without a state; "reopen" with undo
 *   (the undo of a "done" just set) sends ?undo=true, which only clears "done", instead of the explicit reopen;
 * - the open-link route (POST /api/notes/{id}/open-link, no body), which answers the address of a mail on request;
 * - the check on return (POST /api/notes/{id}/recheck, no body), which asks the mailbox about one mail and answers the note;
 * - "mark all shown done" (POST /api/notes/done) with the tab, the count, the list time and the tab's digest of one counts
 *   answer, each sent unchanged.
 *
 * Filters that are null are not sent. The search text is sent normalised and only when it is not blank; in the bulk body a blank
 * search is null. The age filter goes out only as the instant the page service computed (receivedBefore).
 * @param filter - Filter, tab, order and page of the list
 * @param messageRefId - The message reference id of a note
 * @param action - Which fact to set or clear
 * @param undo - True when a reopen is the undo of a "done" just set
 * @param target - Tab, count, list time and digest of the counts answer the owner confirmed
 */
import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiRoutes, noteDoneUrl, noteKeptOpenUrl, noteOpenLinkUrl, noteRecheckUrl } from '../../domain/constants/api-routes.constants';
import { noteStateQuery } from '../../domain/helpers/note-filter-query.helper';
import { normalizeSearchText } from '../../domain/helpers/search-text.helper';
import { BulkDoneTarget } from '../../domain/models/notes/bulk-done-target.interface';
import { MailOpenLinkResolved } from '../../domain/models/notes/mail-open-link-resolved.interface';
import { MarkShownDoneAnswer } from '../../domain/models/notes/mark-shown-done-answer.interface';
import { MarkShownDoneRequest } from '../../domain/models/notes/mark-shown-done-request.interface';
import { NoteAction } from '../../domain/models/notes/note-action.type';
import { NoteListFilter } from '../../domain/models/notes/note-list-filter.interface';
import { NoteListItem } from '../../domain/models/notes/note-list-item.interface';
import { NoteStateCounts } from '../../domain/models/notes/note-state-counts.interface';
import { PagedList } from '../../domain/models/shared/paged-list.interface';
import { withSearch } from './search-params.helper';

const UNDO_PARAMETER = 'undo';

@Injectable({ providedIn: 'root' })
export class DataNotesService {
  private readonly http = inject(HttpClient);

  list(filter: NoteListFilter): Observable<PagedList<NoteListItem>> {
    let params = new HttpParams().set('sort', filter.sort).set('page', filter.page).set('pageSize', filter.pageSize).set('state', noteStateQuery(filter));
    if (filter.focus !== undefined) params = params.set('focus', filter.focus);
    return this.http.get<PagedList<NoteListItem>>(ApiRoutes.NOTES, { params: this.withSelection(params, filter) });
  }

  counts(filter: NoteListFilter): Observable<NoteStateCounts> {
    return this.http.get<NoteStateCounts>(ApiRoutes.NOTES_COUNTS, { params: this.withSelection(new HttpParams(), filter) });
  }

  act(messageRefId: string, action: NoteAction, undo = false): Observable<void> {
    switch (action) {
      case 'done':
        return this.http.put<void>(noteDoneUrl(messageRefId), null);
      case 'reopen':
        return this.http.delete<void>(noteDoneUrl(messageRefId), undo ? { params: new HttpParams().set(UNDO_PARAMETER, true) } : {});
      case 'keep-open':
        return this.http.put<void>(noteKeptOpenUrl(messageRefId), null);
      case 'release':
        return this.http.delete<void>(noteKeptOpenUrl(messageRefId));
    }
  }

  resolveOpenLink(messageRefId: string): Observable<MailOpenLinkResolved> {
    return this.http.post<MailOpenLinkResolved>(noteOpenLinkUrl(messageRefId), null);
  }

  recheck(messageRefId: string): Observable<NoteListItem> {
    return this.http.post<NoteListItem>(noteRecheckUrl(messageRefId), null);
  }

  markShownDone(filter: NoteListFilter, target: BulkDoneTarget): Observable<MarkShownDoneAnswer> {
    const body: MarkShownDoneRequest = {
      filter: {
        minImportance: filter.minImportance,
        kind: filter.kind,
        accountId: filter.accountId,
        hasDeadline: filter.hasDeadline,
        search: normalizeSearchText(filter.search ?? '') || null,
        receivedBefore: filter.receivedBefore,
        state: target.state,
      },
      count: target.count,
      listedAtUtc: target.listedAtUtc,
      digest: target.digest,
    };
    return this.http.post<MarkShownDoneAnswer>(ApiRoutes.NOTES_DONE, body);
  }

  private withSelection(params: HttpParams, filter: NoteListFilter): HttpParams {
    let result = params;
    if (filter.minImportance !== null) result = result.set('minImportance', filter.minImportance);
    if (filter.kind !== null) result = result.set('kind', filter.kind);
    if (filter.accountId !== null) result = result.set('accountId', filter.accountId);
    if (filter.hasDeadline !== null) result = result.set('hasDeadline', filter.hasDeadline);
    if (filter.receivedBefore !== null) result = result.set('receivedBefore', filter.receivedBefore);
    return withSearch(result, filter.search);
  }
}
