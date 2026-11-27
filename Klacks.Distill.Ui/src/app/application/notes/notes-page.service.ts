// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * State of the notes page: the filter, the current page of notes, the mailboxes for the mailbox filter, loading and the
 * error text key. The notes load through the shared PagedListLoader: a newer request replaces an older one, so a slow
 * answer never overwrites a newer filter, and a 401 gives no text (the sign-in page takes over). Read-only signals only.
 * The filter comes from the address (see noteFilterFromQuery): the first selection always asks, a later one asks again on
 * page 1 only when it differs from the current one, so a query change that leaves the filter as it is asks nothing.
 * @param filter - Filter, search text, sort and page of the list
 * @param result - The page the API returned last; null before the first answer
 * @param accounts - The mailboxes offered by the mailbox filter
 * @param loading - True while a request is open
 * @param errorKey - i18n key of the error text of the last request; null when it worked
 */
import { DestroyRef, inject, Injectable, signal } from '@angular/core';
import { DEFAULT_NOTE_SORT } from '../../domain/constants/note-filter.constants';
import { DEFAULT_PAGE_SIZE, FIRST_PAGE } from '../../domain/constants/paging.constants';
import { sameNoteFilter } from '../../domain/helpers/note-filter-query.helper';
import { SourceAccountSummary } from '../../domain/models/mailboxes/source-account-summary.interface';
import { NoteFilterSelection } from '../../domain/models/notes/note-filter-selection.type';
import { NoteListFilter } from '../../domain/models/notes/note-list-filter.interface';
import { NoteListItem } from '../../domain/models/notes/note-list-item.interface';
import { DataNotesService } from '../../infrastructure/api/data-notes.service';
import { DataSourceAccountsService } from '../../infrastructure/api/data-source-accounts.service';
import { PagedListLoader } from '../shared/paged-list-loader';

export const DEFAULT_NOTE_FILTER: NoteListFilter = {
  minImportance: null,
  kind: null,
  accountId: null,
  hasDeadline: null,
  sort: DEFAULT_NOTE_SORT,
  page: FIRST_PAGE,
  pageSize: DEFAULT_PAGE_SIZE,
};

@Injectable()
export class NotesPageService {
  private readonly notesApi = inject(DataNotesService);
  private readonly accountsApi = inject(DataSourceAccountsService);
  private readonly notes = new PagedListLoader<NoteListFilter, NoteListItem>((filter) => this.notesApi.list(filter), inject(DestroyRef));
  private readonly currentFilter = signal<NoteListFilter>(DEFAULT_NOTE_FILTER);
  private readonly accountList = signal<readonly SourceAccountSummary[]>([]);
  private selected = false;

  readonly filter = this.currentFilter.asReadonly();
  readonly result = this.notes.result;
  readonly accounts = this.accountList.asReadonly();
  readonly loading = this.notes.loading;
  readonly errorKey = this.notes.errorKey;

  loadAccounts(): void {
    this.accountsApi.list().subscribe({
      next: (accounts) => this.accountList.set(accounts),
      error: () => this.accountList.set([]),
    });
  }

  select(selection: NoteFilterSelection): void {
    if (this.selected && sameNoteFilter(this.currentFilter(), selection)) return;
    this.selected = true;
    this.currentFilter.update((filter) => ({ ...filter, ...selection, page: FIRST_PAGE }));
    this.reload();
  }

  changePage(page: number): void {
    this.currentFilter.update((filter) => ({ ...filter, page }));
    this.reload();
  }

  reload(): void {
    this.notes.load(this.currentFilter());
  }
}
