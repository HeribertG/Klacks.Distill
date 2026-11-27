// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * State of the page "Abgelegt und aufgegeben": the shown tab, the stored bulk mail (with its filter "important, waiting"
 * and page) and the messages Distill gave up on (with their page). Each list loads on its own: a newer request replaces
 * an older one, and a failure of one list does not touch the other. Showing a tab goes to its page 1 and loads it.
 * @param activeTab - The tab that is shown
 * @param bulkQuery - Filter and page of the bulk list
 * @param failedPage - Page of the given-up list
 * @param bulk - The loaded bulk list with its loading and error state
 * @param failed - The loaded given-up list with its loading and error state
 */
import { DestroyRef, inject, Injectable, signal } from '@angular/core';
import { DEFAULT_PAGE_SIZE, FIRST_PAGE } from '../../domain/constants/paging.constants';
import { BulkListQuery } from '../../domain/models/messages/bulk-list-query.interface';
import { BulkMessageItem } from '../../domain/models/messages/bulk-message-item.interface';
import { FailedMessageItem } from '../../domain/models/messages/failed-message-item.interface';
import { DataMessagesService } from '../../infrastructure/api/data-messages.service';
import { BULK_TAB } from './messages-tab.constants';
import { MessagesTab } from './messages-tab.type';
import { PagedListLoader } from '../shared/paged-list-loader';

export const DEFAULT_BULK_QUERY: BulkListQuery = { waitingOnly: false, page: FIRST_PAGE, pageSize: DEFAULT_PAGE_SIZE };

@Injectable()
export class MessagesPageService {
  private readonly api = inject(DataMessagesService);
  private readonly destroyRef = inject(DestroyRef);

  private readonly activeTabState = signal<MessagesTab>(BULK_TAB);
  private readonly bulkQueryState = signal<BulkListQuery>(DEFAULT_BULK_QUERY);
  private readonly failedPageState = signal(FIRST_PAGE);
  readonly activeTab = this.activeTabState.asReadonly();
  readonly bulkQuery = this.bulkQueryState.asReadonly();
  readonly failedPage = this.failedPageState.asReadonly();

  readonly bulk = new PagedListLoader<BulkListQuery, BulkMessageItem>((query) => this.api.bulk(query), this.destroyRef);
  readonly failed = new PagedListLoader<number, FailedMessageItem>((page) => this.api.failed(page, DEFAULT_PAGE_SIZE), this.destroyRef);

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
}
