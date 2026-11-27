// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * State of the page "Abgelegt und aufgegeben": the shown tab, the search text of both lists, the stored bulk mail (with
 * its filter "important, waiting" and page) and the messages Distill gave up on (with their page). Each list loads on its
 * own: a newer request replaces an older one, and a failure of one list does not touch the other. Showing a tab goes to
 * its page 1 and loads it. A new search text goes to page 1 of both lists and loads the shown one; the text is stored
 * normalised (trimmed, at most five words and 100 characters), and one that only differs by spaces asks nothing. The
 * accounts are read once when asked, so the lists can name an account; when they cannot be read, the list stays empty.
 * @param activeTab - The tab that is shown
 * @param search - The normalised search text of both lists; empty when there is none
 * @param bulkQuery - Filter, search text and page of the bulk list
 * @param failedPage - Page of the given-up list
 * @param bulk - The loaded bulk list with its loading and error state
 * @param failed - The loaded given-up list with its loading and error state
 * @param accounts - The accounts as the API listed them; empty before the answer or when they could not be read
 */
import { DestroyRef, inject, Injectable, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { DEFAULT_PAGE_SIZE, FIRST_PAGE } from '../../domain/constants/paging.constants';
import { normalizeSearchText } from '../../domain/helpers/search-text.helper';
import { SourceAccountSummary } from '../../domain/models/mailboxes/source-account-summary.interface';
import { BulkListQuery } from '../../domain/models/messages/bulk-list-query.interface';
import { BulkMessageItem } from '../../domain/models/messages/bulk-message-item.interface';
import { FailedMessageItem } from '../../domain/models/messages/failed-message-item.interface';
import { DataMessagesService } from '../../infrastructure/api/data-messages.service';
import { DataSourceAccountsService } from '../../infrastructure/api/data-source-accounts.service';
import { BULK_TAB } from './messages-tab.constants';
import { MessagesTab } from './messages-tab.type';
import { PagedListLoader } from '../shared/paged-list-loader';

export const DEFAULT_BULK_QUERY: BulkListQuery = { waitingOnly: false, page: FIRST_PAGE, pageSize: DEFAULT_PAGE_SIZE };

@Injectable()
export class MessagesPageService {
  private readonly api = inject(DataMessagesService);
  private readonly accountsApi = inject(DataSourceAccountsService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly accountList = signal<readonly SourceAccountSummary[]>([]);
  readonly accounts = this.accountList.asReadonly();

  private readonly activeTabState = signal<MessagesTab>(BULK_TAB);
  private readonly searchState = signal('');
  private readonly bulkQueryState = signal<BulkListQuery>(DEFAULT_BULK_QUERY);
  private readonly failedPageState = signal(FIRST_PAGE);
  readonly activeTab = this.activeTabState.asReadonly();
  readonly search = this.searchState.asReadonly();
  readonly bulkQuery = this.bulkQueryState.asReadonly();
  readonly failedPage = this.failedPageState.asReadonly();

  readonly bulk = new PagedListLoader<BulkListQuery, BulkMessageItem>((query) => this.api.bulk(query), this.destroyRef);
  readonly failed = new PagedListLoader<number, FailedMessageItem>(
    (page) => this.api.failed(page, DEFAULT_PAGE_SIZE, this.searchState()),
    this.destroyRef,
  );

  load(search = ''): void {
    this.applySearch(normalizeSearchText(search));
    this.loadBulk();
  }

  loadAccounts(): void {
    this.accountsApi.list().pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: (accounts) => this.accountList.set(accounts),
      error: () => this.accountList.set([]),
    });
  }

  changeSearch(search: string): void {
    const trimmed = normalizeSearchText(search);
    if (trimmed === this.searchState()) return;
    this.applySearch(trimmed);
    this.reload();
  }

  loadBulk(): void {
    this.bulk.load(this.bulkQuery());
  }

  setWaitingOnly(waitingOnly: boolean): void {
    this.bulkQueryState.update((query) => ({ ...query, waitingOnly, page: FIRST_PAGE }));
    this.loadBulk();
  }

  changeBulkPage(page: number): void {
    this.bulkQueryState.update((query) => ({ ...query, page }));
    this.loadBulk();
  }

  loadFailed(): void {
    this.failed.load(this.failedPage());
  }

  changeFailedPage(page: number): void {
    this.failedPageState.set(page);
    this.loadFailed();
  }

  selectTab(tab: MessagesTab): void {
    this.activeTabState.set(tab);
    if (tab === BULK_TAB) {
      this.bulkQueryState.update((query) => ({ ...query, page: FIRST_PAGE }));
      this.loadBulk();
      return;
    }
    this.failedPageState.set(FIRST_PAGE);
    this.loadFailed();
  }

  reload(): void {
    if (this.activeTab() === BULK_TAB) {
      this.loadBulk();
      return;
    }
    this.loadFailed();
  }

  private applySearch(search: string): void {
    this.searchState.set(search);
    this.bulkQueryState.update((query) => ({ ...query, search, page: FIRST_PAGE }));
    this.failedPageState.set(FIRST_PAGE);
  }
}
