// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * State of the notes page: the filter, the current page of notes, the mailboxes for the mailbox filter, loading and the
 * error text key. The notes load through the shared PagedListLoader: a newer request replaces an older one, so a slow
 * answer never overwrites a newer filter, and a 401 gives no text (the sign-in page takes over). Read-only signals only.
 * The search text is stored normalised (trimmed, at most five words and 100 characters); a change of it goes back to page 1, one that only differs by spaces asks nothing.
 * @param filter - Filter, search text, sort and page of the list
 * @param result - The page the API returned last; null before the first answer
 * @param accounts - The mailboxes offered by the mailbox filter
 * @param loading - True while a request is open
 * @param errorKey - i18n key of the error text of the last request; null when it worked
 */
import { DestroyRef, inject, Injectable, signal } from '@angular/core';
import { DEFAULT_PAGE_SIZE, FIRST_PAGE } from '../../domain/constants/paging.constants';
import { normalizeSearchText } from '../../domain/helpers/search-text.helper';
import { SourceAccountSummary } from '../../domain/models/mailboxes/source-account-summary.interface';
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
  sort: 'Importance',
  page: FIRST_PAGE,
  pageSize: DEFAULT_PAGE_SIZE,
};

type FilterChange = Partial<Omit<NoteListFilter, 'page' | 'pageSize' | 'search'>>;

@Injectable()
export class NotesPageService {
  private readonly notesApi = inject(DataNotesService);
  private readonly accountsApi = inject(DataSourceAccountsService);
  private readonly notes = new PagedListLoader<NoteListFilter, NoteListItem>((filter) => this.notesApi.list(filter), inject(DestroyRef));
  private readonly currentFilter = signal<NoteListFilter>(DEFAULT_NOTE_FILTER);
  private readonly accountList = signal<readonly SourceAccountSummary[]>([]);

  readonly filter = this.currentFilter.asReadonly();
  readonly result = this.notes.result;
  readonly accounts = this.accountList.asReadonly();
  readonly loading = this.notes.loading;
  readonly errorKey = this.notes.errorKey;

  load(search = ''): void {
    this.currentFilter.update((filter) => ({ ...filter, search: normalizeSearchText(search) }));
    this.accountsApi.list().subscribe({
      next: (accounts) => this.accountList.set(accounts),
      error: () => this.accountList.set([]),
    });
    this.reload();
  }

  changeFilter(change: FilterChange): void {
    this.currentFilter.update((filter) => ({ ...filter, ...change, page: FIRST_PAGE }));
    this.reload();
  }

  changeSearch(search: string): void {
    const trimmed = normalizeSearchText(search);
    if (trimmed === (this.currentFilter().search ?? '')) return;
    this.currentFilter.update((filter) => ({ ...filter, search: trimmed, page: FIRST_PAGE }));
    this.reload();
  }

  resetFilters(): void {
    this.currentFilter.update((filter) => ({ ...DEFAULT_NOTE_FILTER, sort: filter.sort, search: '' }));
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
