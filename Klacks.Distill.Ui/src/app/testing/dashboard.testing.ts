// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Test data and request helpers of the dashboard specs: a note, an account, a pipeline status and the answers to every
 * read of the page, so each spec names only what differs.
 * @param http - The HttpTestingController of the spec
 */
import { HttpTestingController, TestRequest } from '@angular/common/http/testing';
import { LlmModel } from '../domain/models/llm/llm-model.interface';
import { LlmProvider } from '../domain/models/llm/llm-provider.interface';
import { NEWEST_NOTE_SORT } from '../domain/constants/note-filter.constants';
import { SourceAccountSummary } from '../domain/models/mailboxes/source-account-summary.interface';
import { NoteListItem } from '../domain/models/notes/note-list-item.interface';
import { PipelineStatus } from '../domain/models/pipeline/pipeline-status.interface';
import { DistillSettings } from '../domain/models/settings/distill-settings.interface';
import { PagedList } from '../domain/models/shared/paged-list.interface';

export const NOTES_URL = '/api/notes';
export const ACCOUNTS_URL = '/api/source-accounts';
export const BULK_URL = '/api/messages/bulk';
export const FAILED_URL = '/api/messages/failed';
export const SETTINGS_URL = '/api/settings';
export const STATUS_URL = '/api/pipeline/status';
export const START_URL = '/api/pipeline/start';
export const PROVIDERS_URL = '/api/llm/providers';
export const MODELS_URL = '/api/llm/models';

export const dashboardNote = (id: string, receivedUtc: string, change: Partial<NoteListItem> = {}): NoteListItem => ({
  messageRefId: id,
  sourceAccountId: 'a-1',
  sourceAccountName: 'Privat',
  platform: 'Mail',
  senderName: 'Anna',
  senderAddress: 'anna@example.org',
  subject: 'Betreff',
  receivedUtc,
  topic: `Topic ${id}`,
  gist: 'Kurz',
  expectedAction: null,
  deadline: null,
  importance: 3,
  kind: 'Request',
  reason: 'Weil',
  gistKind: 'Summary',
  chatContext: null,
  withoutAi: false,
  openUrl: null,
  state: 'Open',
  stateReason: null,
  doneUtc: null,
  keptOpenUtc: null,
  sourceReadState: 'Unknown',
  sourceReadUtc: null,
  notice: 'None',
  ...change,
});

export const dashboardAccount = (change: Partial<SourceAccountSummary> = {}): SourceAccountSummary => ({
  id: 'a-1',
  displayName: 'Privat',
  host: 'imap.example.org',
  userName: 'anna@example.org',
  folder: 'INBOX',
  isEnabled: true,
  lastSyncUtc: '2026-11-28T09:00:00Z',
  lastError: null,
  authKind: 'Password',
  needsSignIn: false,
  kind: 'Imap',
  processingMode: 'Distill',
  aiAllowed: true,
  notifyPreviewEnabled: false,
  includeBotMessages: false,
  iconKey: null,
  ...change,
});

export const dashboardStatus = (change: Partial<PipelineStatus> = {}): PipelineStatus => ({
  running: false,
  runningSinceUtc: null,
  lastPass: {
    startedUtc: '2026-11-28T09:58:00Z',
    finishedUtc: '2026-11-28T10:00:00Z',
    outcome: 'Completed',
    counters: {
      fetched: 12,
      distilled: 3,
      bulk: 7,
      failed: 0,
      deferred: 0,
      skippedForBudget: 0,
      skippedNoLlm: 0,
      llmUnavailable: 0,
      bulkPromoted: 0,
      bulkUnchecked: 0,
      bulkRechecked: 0,
      bulkRecheckPromoted: 0,
      bulkRecheckGivenUp: 0,
      bulkRecheckGone: 0,
      notified: 2,
      notesPurged: 0,
      referencesRemoved: 0,
      referencesBared: 0,
      modelGateCause: null,
    },
  },
  pollingEnabled: true,
  pollIntervalMinutes: 15,
  ...change,
});

export const pagedOf = <T>(items: readonly T[], totalCount = items.length): PagedList<T> => ({ items, totalCount, page: 1, pageSize: 100 });

export interface DashboardAnswers {
  readonly newest?: PagedList<NoteListItem>;
  readonly written?: PagedList<NoteListItem>;
  readonly deadlines?: PagedList<NoteListItem>;
  readonly accounts?: readonly SourceAccountSummary[];
  readonly waiting?: number;
  readonly failed?: number;
  readonly settings?: DistillSettings;
}

export const newestRequest = (http: HttpTestingController): TestRequest =>
  http.expectOne((request) => request.url === NOTES_URL && request.params.get('sort') === NEWEST_NOTE_SORT && request.params.get('state') === 'Open');

export const writtenRequest = (http: HttpTestingController): TestRequest =>
  http.expectOne((request) => request.url === NOTES_URL && request.params.get('sort') === NEWEST_NOTE_SORT && request.params.get('state') === 'All');

export const deadlineRequest = (http: HttpTestingController): TestRequest =>
  http.expectOne((request) => request.url === NOTES_URL && request.params.get('hasDeadline') === 'true');

export function answerTiles(http: HttpTestingController, answers: DashboardAnswers = {}): void {
  newestRequest(http).flush(answers.newest ?? pagedOf([]));
  writtenRequest(http).flush(answers.written ?? pagedOf([]));
  deadlineRequest(http).flush(answers.deadlines ?? pagedOf([]));
  http.expectOne(ACCOUNTS_URL).flush(answers.accounts ?? [dashboardAccount()]);
  http.expectOne((request) => request.url === BULK_URL).flush(pagedOf([], answers.waiting ?? 0));
  http.expectOne((request) => request.url === FAILED_URL).flush(pagedOf([], answers.failed ?? 0));
  http.expectOne(SETTINGS_URL).flush(answers.settings ?? { noteLanguage: 'de', dailyTokenBudget: 200000, tokensUsedToday: 1234 });
}

export function answerReadiness(http: HttpTestingController, providers: readonly LlmProvider[] = [], models: readonly LlmModel[] = []): void {
  http.expectOne(PROVIDERS_URL).flush(providers);
  http.expectOne(MODELS_URL).flush(models);
}
