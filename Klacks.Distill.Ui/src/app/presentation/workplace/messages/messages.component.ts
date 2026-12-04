// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The page "Abgelegt und aufgegeben": two tabs. "Abgelegt" lists the stored bulk mail (advertising and automatic mail
 * without a note) with its state and a legend that explains the states; it can be narrowed to the mail that waits for its
 * note. "Aufgegeben" lists the messages Distill gave up, each with its reason as a plain sentence and its external id (small,
 * selectable, never a headline); a mail without a stored sender and subject says so instead of a blank. Subjects and sender names
 * come from foreign mail and are shown as plain text only, never as HTML or as a link. A chat row (Slack) names its sender
 * ("someone" when the name is empty, never the raw user id) and its conversation through the chat origin instead of a
 * subject; a list that shows a chat row calls its column "subject or conversation". An account is named by the rule of
 * listedAccountName, so a raw Slack team id is never shown. State and requests live in the page service, which ends with
 * the page. A tab loads when it is shown, starting at page 1. A page change of either list
 * brings the top of the page into view. The search term comes from the query parameter "q" of the address (written by the
 * header search) and applies to both lists: the page opens with it and asks the shown list again on page 1 when it changes.
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, ElementRef, inject, OnInit, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute } from '@angular/router';
import { NgbNavModule } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule } from '@ngx-translate/core';
import { map, skip } from 'rxjs';
import { LanguageService } from '../../../application/preferences/language.service';
import { MessagesPageService } from '../../../application/messages/messages-page.service';
import { BULK_TAB, FAILED_TAB } from '../../../application/messages/messages-tab.constants';
import { DEFAULT_PAGE_SIZE } from '../../../domain/constants/paging.constants';
import { SEARCH_QUERY_PARAMETER } from '../../../domain/constants/search.constants';
import { listedAccountName } from '../../../domain/helpers/account-name.helper';
import { bulkStateOf } from '../../../domain/helpers/bulk-state.helper';
import { isChatMessage } from '../../../domain/helpers/chat-message.helper';
import { failureReasonOf } from '../../../domain/helpers/failure-reason.helper';
import { BulkMessageItem } from '../../../domain/models/messages/bulk-message-item.interface';
import { BulkState } from '../../../domain/models/messages/bulk-state.type';
import { FailedMessageItem } from '../../../domain/models/messages/failed-message-item.interface';
import { ChatOriginComponent } from '../../shared/chat-origin/chat-origin.component';
import { ShownAccountNamePipe } from '../../shared/pipes/shown-account-name.pipe';
import { TimestampPipe } from '../../shared/pipes/timestamp.pipe';
import { SimplePaginationComponent } from '../../shared/simple-pagination/simple-pagination.component';
import { BULK_LEGEND_KEYS, BULK_LEGEND_STATES, BULK_STATE_KEYS } from './bulk-state-keys.constants';
import { FAILURE_REASON_KEYS } from './failure-reason-keys.constants';
import { ExplanationComponent } from '../../shared/explanation/explanation.component';

const SUBJECT_COLUMN_KEY = 'messages.column.subject';
const SUBJECT_OR_CONVERSATION_COLUMN_KEY = 'messages.column.subject-or-conversation';

@Component({
  selector: 'app-messages',
  imports: [TranslateModule, NgbNavModule, SimplePaginationComponent, TimestampPipe, ChatOriginComponent, ShownAccountNamePipe, ExplanationComponent],
  providers: [MessagesPageService],
  templateUrl: './messages.component.html',
  styleUrl: './messages.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MessagesComponent implements OnInit {
  protected readonly messages = inject(MessagesPageService);
  protected readonly language = inject(LanguageService).language;
  private readonly route = inject(ActivatedRoute);
  private readonly destroyRef = inject(DestroyRef);
  private readonly messagesPage = viewChild.required<ElementRef<HTMLElement>>('messagesPage');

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
    this.messages.loadAccounts();
    this.messages.load(this.route.snapshot.queryParamMap.get(SEARCH_QUERY_PARAMETER) ?? '');
    this.route.queryParamMap
      .pipe(
        map((params) => params.get(SEARCH_QUERY_PARAMETER) ?? ''),
        skip(1),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((term) => this.messages.changeSearch(term));
  }

  protected onTabChange(nextId: unknown): void {
    this.messages.selectTab(nextId === FAILED_TAB ? FAILED_TAB : BULK_TAB);
  }

  protected changeBulkPage(page: number): void {
    this.messages.changeBulkPage(page);
    this.showPageTop();
  }

  protected changeFailedPage(page: number): void {
    this.messages.changeFailedPage(page);
    this.showPageTop();
  }

  private showPageTop(): void {
    const top = this.messagesPage().nativeElement;
    if (typeof top.scrollIntoView === 'function') top.scrollIntoView({ block: 'start' });
  }

  protected stateOf(item: BulkMessageItem): BulkState {
    return bulkStateOf(item);
  }

  protected isChat(item: BulkMessageItem | FailedMessageItem): boolean {
    return isChatMessage(item.platform, item.chatContext);
  }

  protected subjectColumnKey(items: readonly (BulkMessageItem | FailedMessageItem)[]): string {
    return items.some((item) => this.isChat(item)) ? SUBJECT_OR_CONVERSATION_COLUMN_KEY : SUBJECT_COLUMN_KEY;
  }

  protected accountNameOf(item: BulkMessageItem | FailedMessageItem): string | null {
    return listedAccountName(this.messages.accounts(), item.sourceAccountId, item.sourceAccountName, this.isChat(item));
  }

  protected reasonKey(item: FailedMessageItem): string {
    return FAILURE_REASON_KEYS[failureReasonOf(item.failureReason)];
  }

  protected headerMissing(item: FailedMessageItem): boolean {
    return !this.isChat(item) && !item.senderName && !item.senderAddress && !item.subject;
  }
}
