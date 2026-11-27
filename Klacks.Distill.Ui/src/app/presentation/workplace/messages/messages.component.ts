// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The page "Abgelegt und aufgegeben": two tabs. "Abgelegt" lists the stored bulk mail (advertising and automatic mail
 * without a note) with its state and a legend that explains the states; it can be narrowed to the mail that waits for its
 * note. "Aufgegeben" lists the mail Distill tried several times and could not write a note for. Subjects and sender names
 * come from foreign mail and are shown as plain text only, never as HTML or as a link. State and requests live in the
 * page service, which ends with the page. A tab loads when it is shown, starting at page 1.
 */
import { ChangeDetectionStrategy, Component, computed, inject, OnInit } from '@angular/core';
import { NgbNavModule } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule } from '@ngx-translate/core';
import { LanguageService } from '../../../application/preferences/language.service';
import { MessagesPageService } from '../../../application/messages/messages-page.service';
import { BULK_TAB, FAILED_TAB } from '../../../application/messages/messages-tab.constants';
import { DEFAULT_PAGE_SIZE } from '../../../domain/constants/paging.constants';
import { bulkStateOf } from '../../../domain/helpers/bulk-state.helper';
import { BulkMessageItem } from '../../../domain/models/messages/bulk-message-item.interface';
import { BulkState } from '../../../domain/models/messages/bulk-state.type';
import { TimestampPipe } from '../../shared/pipes/timestamp.pipe';
import { SimplePaginationComponent } from '../../shared/simple-pagination/simple-pagination.component';
import { BULK_LEGEND_KEYS, BULK_LEGEND_STATES, BULK_STATE_KEYS } from './bulk-state-keys.constants';

@Component({
  selector: 'app-messages',
  imports: [TranslateModule, NgbNavModule, SimplePaginationComponent, TimestampPipe],
  providers: [MessagesPageService],
  templateUrl: './messages.component.html',
  styleUrl: './messages.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MessagesComponent implements OnInit {
  protected readonly messages = inject(MessagesPageService);
  protected readonly language = inject(LanguageService).language;

  protected readonly pageSize = DEFAULT_PAGE_SIZE;
  protected readonly bulkTab = BULK_TAB;
  protected readonly failedTab = FAILED_TAB;
  protected readonly stateKeys = BULK_STATE_KEYS;
  protected readonly legendStates = BULK_LEGEND_STATES;
  protected readonly legendKeys = BULK_LEGEND_KEYS;

  protected readonly loading = computed(() =>
    this.messages.activeTab() === BULK_TAB ? this.messages.bulk.loading() : this.messages.failed.loading(),
  );

  ngOnInit(): void {
    this.messages.loadBulk();
  }

  protected onTabChange(nextId: unknown): void {
    this.messages.selectTab(nextId === FAILED_TAB ? FAILED_TAB : BULK_TAB);
  }

  protected stateOf(item: BulkMessageItem): BulkState {
    return bulkStateOf(item);
  }
}
