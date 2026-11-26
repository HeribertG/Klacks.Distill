// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * State of the notes page: the filter, the current page of notes, the mailboxes for the mailbox filter, loading and the
 * error text key. A newer request replaces an older one, so a slow answer never overwrites a newer filter.
 * @param filter - Filter, sort and page of the list
 * @param result - The page the API returned last; null before the first answer
 * @param accounts - The mailboxes offered by the mailbox filter
 * @param loading - True while a request is open
 * @param errorKey - i18n key of the error text of the last request; null when it worked
 */
import { DestroyRef, inject, Injectable, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { catchError, map, Observable, of, Subject, switchMap } from 'rxjs';
import { DEFAULT_PAGE_SIZE, FIRST_PAGE } from '../../domain/constants/paging.constants';
import { errorKeyFor } from '../../domain/helpers/error-key.helper';
import { statusOf } from '../../domain/helpers/http-status.helper';
import { SourceAccountSummary } from '../../domain/models/mailboxes/source-account-summary.interface';
import { NoteListFilter } from '../../domain/models/notes/note-list-filter.interface';
import { NoteListItem } from '../../domain/models/notes/note-list-item.interface';
import { PagedList } from '../../domain/models/shared/paged-list.interface';
import { DataNotesService } from '../../infrastructure/api/data-notes.service';
import { DataSourceAccountsService } from '../../infrastructure/api/data-source-accounts.service';

export const DEFAULT_NOTE_FILTER: NoteListFilter = {
  minImportance: null,
  kind: null,
  accountId: null,
  hasDeadline: null,
  sort: 'Importance',
  page: FIRST_PAGE,
  pageSize: DEFAULT_PAGE_SIZE,
};

type NotesAnswer =
  | { readonly ok: true; readonly page: PagedList<NoteListItem> }
  | { readonly ok: false; readonly status: number };
type FilterChange = Partial<Omit<NoteListFilter, 'page' | 'pageSize'>>;

@Injectable()
export class NotesPageService {
  private readonly notesApi = inject(DataNotesService);
  private readonly accountsApi = inject(DataSourceAccountsService);
  private readonly requests = new Subject<NoteListFilter>();

  readonly filter = signal<NoteListFilter>(DEFAULT_NOTE_FILTER);
  readonly result = signal<PagedList<NoteListItem> | null>(null);
  readonly accounts = signal<readonly SourceAccountSummary[]>([]);
  readonly loading = signal(false);
  readonly errorKey = signal<string | null>(null);

  constructor() {
    this.requests
      .pipe(
        switchMap((filter) => this.fetch(filter)),
        takeUntilDestroyed(inject(DestroyRef)),
      )
      .subscribe((answer) => this.accept(answer));
  }

  load(): void {
    this.accountsApi.list().subscribe({
      next: (accounts) => this.accounts.set(accounts),
      error: () => this.accounts.set([]),
    });
    this.reload();
  }

  changeFilter(change: FilterChange): void {
    this.filter.update((filter) => ({ ...filter, ...change, page: FIRST_PAGE }));
    this.reload();
  }

  changePage(page: number): void {
    this.filter.update((filter) => ({ ...filter, page }));
    this.reload();
  }

  reload(): void {
    this.loading.set(true);
    this.requests.next(this.filter());
  }

  private fetch(filter: NoteListFilter): Observable<NotesAnswer> {
    return this.notesApi.list(filter).pipe(
      map((page): NotesAnswer => ({ ok: true, page })),
      catchError((error: unknown) => of<NotesAnswer>({ ok: false, status: statusOf(error) })),
    );
  }

  private accept(answer: NotesAnswer): void {
    this.loading.set(false);
    if (answer.ok) {
      this.errorKey.set(null);
      this.result.set(answer.page);
      return;
    }
    this.errorKey.set(errorKeyFor(answer.status, {}));
  }
}
