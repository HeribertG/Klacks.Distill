// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { importProvidersFrom } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TranslateLoader, TranslateModule, TranslateService } from '@ngx-translate/core';
import { CLOCK } from '../../../application/polling/clock.token';
import { WAIT } from '../../../application/polling/wait.token';
import { LanguageService } from '../../../application/preferences/language.service';
import { StorageKeys } from '../../../domain/constants/storage-keys.constants';
import { formatTime, formatTimestamp } from '../../../domain/helpers/date-format.helper';
import { SourceAccountSummary } from '../../../domain/models/mailboxes/source-account-summary.interface';
import { PipelinePassCounters } from '../../../domain/models/pipeline/pipeline-pass-counters.interface';
import { PipelineLastPass } from '../../../domain/models/pipeline/pipeline-last-pass.interface';
import { PipelineStatus } from '../../../domain/models/pipeline/pipeline-status.interface';
import { BundledTranslateLoader } from '../../../testing/bundled-translate-loader.testing';
import { PreferenceStorageService } from '../../../infrastructure/storage/preference-storage.service';
import { modelOf, providerOf } from '../../../testing/ai-settings.testing';
import { ManualWait } from '../../../testing/manual-wait.testing';
import { RunComponent } from './run.component';

const STATUS_URL = '/api/pipeline/status';
const START_URL = '/api/pipeline/start';
const ACCOUNTS_URL = '/api/source-accounts';
const SINCE = '2026-11-26T10:00:00Z';
const START_SENT_AT = Date.parse('2026-11-26T10:00:00Z');
const IDLE: PipelineStatus = { running: false, runningSinceUtc: null, lastPass: null, pollingEnabled: true, pollIntervalMinutes: 5 };
const RUNNING: PipelineStatus = { ...IDLE, running: true, runningSinceUtc: SINCE };
const ZEROS: PipelinePassCounters = {
  fetched: 0,
  distilled: 0,
  bulk: 0,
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
  notified: 0,
  notesPurged: 0,
  referencesRemoved: 0,
  referencesBared: 0,
  modelGateCause: null,
};

const lastPass = (overrides: Partial<PipelineLastPass> = {}): PipelineLastPass => ({
  startedUtc: '2026-11-26T10:00:05Z',
  finishedUtc: '2026-11-26T10:02:10Z',
  outcome: 'Completed',
  counters: ZEROS,
  ...overrides,
});

const account = (overrides: Partial<SourceAccountSummary> = {}): SourceAccountSummary => ({
  id: 'a-1',
  displayName: 'Privat',
  host: 'imap.example.org',
  userName: 'ich@example.org',
  folder: 'INBOX',
  isEnabled: true,
  lastSyncUtc: '2026-11-26T09:00:00Z',
  lastError: null,
  authKind: 'Password',
  needsSignIn: false,
  kind: 'Imap',
  processingMode: 'Distill',
  aiAllowed: true,
  notifyPreviewEnabled: true,
  includeBotMessages: true,
  ...overrides,
});

const USABLE_PROVIDER = providerOf();
const DEFAULT_MODEL = modelOf({ isDefault: true });

describe('RunComponent', () => {
  let fixture: ComponentFixture<RunComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let wait: ManualWait;
  let translate: TranslateService;

  const create = async (readiness: 'usable' | 'provider-off' | 'failed' = 'usable'): Promise<void> => {
    wait = new ManualWait();
    TestBed.configureTestingModule({
      imports: [RunComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: WAIT, useValue: wait.wait },
        { provide: CLOCK, useValue: () => START_SENT_AT },
        {
          provide: PreferenceStorageService,
          useValue: { read: (key: string) => (key === StorageKeys.LANGUAGE ? 'en' : null), write: vi.fn() },
        },
        importProvidersFrom(TranslateModule.forRoot({ loader: { provide: TranslateLoader, useClass: BundledTranslateLoader } })),
      ],
    });
    translate = TestBed.inject(TranslateService);
    TestBed.inject(LanguageService).start();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(RunComponent);
    fixture.detectChanges();
    answerReadiness(readiness);
    await fixture.whenStable();
    host = fixture.nativeElement as HTMLElement;
  };

  const answerReadiness = (readiness: 'usable' | 'provider-off' | 'failed'): void => {
    http.expectOne('/api/llm/models').flush([DEFAULT_MODEL]);
    const providers = http.expectOne('/api/llm/providers');
    if (readiness === 'failed') {
      providers.flush(null, { status: 500, statusText: 'Server Error' });
      return;
    }
    providers.flush([{ ...USABLE_PROVIDER, isEnabled: readiness === 'usable' }]);
  };

  const settle = async (): Promise<void> => {
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  };

  const open = async (status: PipelineStatus, accounts: readonly SourceAccountSummary[] = []): Promise<void> => {
    await create();
    http.expectOne(ACCOUNTS_URL).flush(accounts);
    http.expectOne(STATUS_URL).flush(status);
    await settle();
  };

  const text = (element: Element | null): string => (element?.textContent ?? '').replace(/\s+/g, ' ').trim();
  const statusRegion = (): HTMLElement => host.querySelector('.status-region') as HTMLElement;
  const startButton = (): HTMLButtonElement => host.querySelector('button.start-button') as HTMLButtonElement;
  const alertRegion = (): HTMLElement => host.querySelector('.start-error') as HTMLElement;
  const counterItems = (): HTMLElement[] => Array.from(host.querySelectorAll('.counter-list li'));
  const mailboxRows = (): HTMLElement[] => Array.from(host.querySelectorAll('.mailboxes-table tbody tr'));
  const cells = (row: HTMLElement): string[] => Array.from(row.querySelectorAll('td')).map((cell) => text(cell));

  afterEach(() => {
    http.verify({ ignoreCancelled: true });
    vi.restoreAllMocks();
    document.documentElement.removeAttribute('lang');
  });

  describe('structure and announcements', () => {
    it('has a heading, an intro and a status region that always exists and is announced politely', async () => {
      await create();

      expect(text(host.querySelector('h1'))).toBe('Pass');
      expect(text(host.querySelector('#run-intro'))).toContain('read-only');
      expect(statusRegion().getAttribute('role')).toBe('status');
      expect(statusRegion().getAttribute('aria-live')).toBe('polite');
      expect(alertRegion().getAttribute('role')).toBe('alert');
      http.expectOne(ACCOUNTS_URL).flush([]);
      http.expectOne(STATUS_URL).flush(IDLE);
    });

    it('says "asking" and not "no pass is running" until the first answer is in, and keeps the start button off', async () => {
      await create();

      expect(text(statusRegion())).toContain('Asking Distill');
      expect(text(statusRegion())).not.toContain('No pass is running');
      expect(startButton().disabled).toBe(true);
      http.expectOne(ACCOUNTS_URL).flush([]);
      http.expectOne(STATUS_URL).flush(IDLE);
    });
  });

  describe('the hint about the AI settings', () => {
    const openWith = async (readiness: 'usable' | 'provider-off' | 'failed'): Promise<void> => {
      await create(readiness);
      http.expectOne(ACCOUNTS_URL).flush([]);
      http.expectOne(STATUS_URL).flush(IDLE);
      await settle();
    };

    it('says in one line with a link to the AI settings that no notes are written when the default model cannot work', async () => {
      await openWith('provider-off');

      const hint = host.querySelector('.note-writing-hint') as HTMLElement;
      expect(text(hint)).toContain('Distill cannot write any notes at the moment');
      expect(hint.querySelector('a')?.getAttribute('href')).toBe('/settings');
    });

    it('says nothing when the default model can work', async () => {
      await openWith('usable');

      expect(host.querySelector('.note-writing-hint')).toBeNull();
    });

    it('says nothing when the AI settings could not be read', async () => {
      await openWith('failed');

      expect(host.querySelector('.note-writing-hint')).toBeNull();
    });
  });

  describe('the status', () => {
    it('says that no pass is running and enables the start button', async () => {
      await open(IDLE);

      expect(text(statusRegion())).toContain('No pass is running.');
      expect(startButton().disabled).toBe(false);
    });

    it('says since when a pass runs, in local time, and keeps the start button off', async () => {
      await open(RUNNING);

      expect(text(statusRegion())).toContain(`A pass has been running since ${formatTime(SINCE, 'en')}`);
      expect(startButton().disabled).toBe(true);
    });

    it('says only "a pass is running" when the start time is not known yet, never "since  o\'clock"', async () => {
      await open({ ...RUNNING, runningSinceUtc: null });

      expect(text(statusRegion())).toContain('A pass is running …');
      expect(text(statusRegion())).not.toContain('since');
    });

    it('shows the automatic interval', async () => {
      await open({ ...IDLE, pollIntervalMinutes: 7 });
      expect(text(host.querySelector('.automatic'))).toBe('Distill reads the accounts automatically every 7 minutes.');
    });

    it('says that automatic passes are off', async () => {
      await open({ ...IDLE, pollingEnabled: false });

      expect(text(host.querySelector('.automatic'))).toContain('switched off');
    });

    it('says "unknown" and never "running" after three failed reads, with a button to check again', async () => {
      await open(RUNNING);
      wait.elapse();
      http.expectOne(STATUS_URL).error(new ProgressEvent('error'));
      wait.elapse();
      http.expectOne(STATUS_URL).error(new ProgressEvent('error'));
      wait.elapse();
      http.expectOne(STATUS_URL).error(new ProgressEvent('error'));
      await settle();

      expect(text(statusRegion())).toContain('whether a pass is running is unknown');
      expect(text(statusRegion())).not.toContain('has been running');
      expect(text(statusRegion())).not.toContain('No pass is running');
      const retry = host.querySelector('button.check-again') as HTMLButtonElement;
      expect(text(retry)).toBe('Check again');

      retry.click();
      http.expectOne(STATUS_URL).flush(IDLE);
      http.expectOne(ACCOUNTS_URL).flush([]);
      await settle();
      expect(text(statusRegion())).toContain('No pass is running.');
      expect(host.querySelector('button.check-again')).toBeNull();
    });

    it('follows a running pass with polling and shows the end', async () => {
      await open(RUNNING);

      wait.elapse();
      http.expectOne(STATUS_URL).flush({ ...IDLE, lastPass: lastPass() });
      await settle();

      expect(text(statusRegion())).toContain('No pass is running.');
      expect(wait.pendingCount).toBe(0);
      http.expectOne(ACCOUNTS_URL).flush([]);
    });

    it('stops polling when the page is left', async () => {
      await open(RUNNING);
      expect(wait.pendingCount).toBe(1);

      fixture.destroy();

      expect(wait.pendingCount).toBe(0);
    });
  });

  describe('starting a pass', () => {
    const clickStart = async (): Promise<void> => {
      startButton().click();
      await settle();
    };

    it('keeps the start button off from the click through the accepted start until the first status is in', async () => {
      await open(IDLE);

      await clickStart();
      expect(startButton().disabled).toBe(true);
      http.expectOne({ method: 'POST', url: START_URL }).flush(null, { status: 202, statusText: 'Accepted' });
      await settle();
      expect(startButton().disabled).toBe(true);
      expect(text(statusRegion())).toContain('Asking Distill');

      http.expectOne(STATUS_URL).flush(RUNNING);
      await settle();
      expect(startButton().disabled).toBe(true);
      expect(text(statusRegion())).toContain('A pass has been running since');
    });

    it('sends only one start when the button is clicked twice', async () => {
      await open(IDLE);

      startButton().click();
      startButton().click();
      await settle();

      expect(http.match(START_URL)).toHaveLength(1);
    });

    it('shows the result of the pass it started, in plain words', async () => {
      await open(IDLE);
      await clickStart();
      http.expectOne(START_URL).flush(null, { status: 202, statusText: 'Accepted' });
      http.expectOne(STATUS_URL).flush(RUNNING);
      wait.elapse();
      http.expectOne(STATUS_URL).flush({ ...IDLE, lastPass: lastPass({ outcome: 'Failed', counters: null }) });
      await settle();

      expect(text(statusRegion())).toContain('The pass ended with an error.');
      http.expectOne(ACCOUNTS_URL).flush([]);
    });

    it('says plainly that it has no result when the last pass is older than the start, and points to the mailboxes', async () => {
      await open({ ...IDLE, lastPass: lastPass({ startedUtc: '2026-11-25T08:00:00Z', finishedUtc: '2026-11-25T08:01:00Z' }) });
      await clickStart();
      http.expectOne(START_URL).flush(null, { status: 202, statusText: 'Accepted' });
      http.expectOne(STATUS_URL).flush({ ...IDLE, lastPass: lastPass({ startedUtc: '2026-11-25T08:00:00Z', finishedUtc: '2026-11-25T08:01:00Z' }) });
      await settle();

      expect(text(statusRegion())).toContain('There is no result for this pass.');
      expect(text(statusRegion())).toContain('under the accounts');
      expect(text(statusRegion())).not.toContain('The pass is finished.');
      http.expectOne(ACCOUNTS_URL).flush([]);
    });

    it('says "no result" also when there is no last pass at all', async () => {
      await open(IDLE);
      await clickStart();
      http.expectOne(START_URL).flush(null, { status: 202, statusText: 'Accepted' });
      http.expectOne(STATUS_URL).flush(IDLE);
      await settle();

      expect(text(statusRegion())).toContain('There is no result for this pass.');
      http.expectOne(ACCOUNTS_URL).flush([]);
    });

    it('treats 409 as "a pass is already running", not as an error', async () => {
      await open(IDLE);
      await clickStart();
      http.expectOne(START_URL).flush({ title: 'Conflict' }, { status: 409, statusText: 'Conflict' });
      http.expectOne(STATUS_URL).flush(RUNNING);
      await settle();

      expect(text(statusRegion())).toContain('A pass is already running. Distill shows its progress here.');
      expect(text(statusRegion())).toContain('A pass has been running since');
      expect(text(alertRegion())).toBe('');
      expect(startButton().disabled).toBe(true);
    });

    it('shows a real error of the start in the alert region', async () => {
      await open(IDLE);
      await clickStart();
      http.expectOne(START_URL).flush(null, { status: 500, statusText: 'Server Error' });
      await settle();

      expect(text(alertRegion())).toBe(translate.instant('errors.generic'));
      expect(startButton().disabled).toBe(false);
    });
  });

  describe('the last pass', () => {
    it('says in plain words that no pass has run since Distill started when there is no last pass', async () => {
      await open(IDLE);

      expect(text(host.querySelector('.last-pass'))).toContain('No pass has run since Distill was last started.');
      expect(host.querySelector('.counter-list')).toBeNull();
    });

    it('shows times in local time, the duration in plain words and the result', async () => {
      await open({ ...IDLE, lastPass: lastPass() });

      const times = text(host.querySelector('.last-pass'));
      expect(times).toContain(formatTimestamp('2026-11-26T10:00:05Z', 'en'));
      expect(times).toContain(formatTimestamp('2026-11-26T10:02:10Z', 'en'));
      expect(times).toContain('2 minutes 5 seconds');
      expect(times).toContain('completed');
    });

    it('explains every counter that is not zero in one sentence and folds the zeros away', async () => {
      await open({
        ...IDLE,
        lastPass: lastPass({ counters: { ...ZEROS, fetched: 12, distilled: 9, skippedForBudget: 3, deferred: 1 } }),
      });

      const items = counterItems().map((item) => text(item));
      expect(items).toHaveLength(4);
      expect(items[0]).toContain('12');
      expect(items[0]).toContain('Fetched');
      expect(items[0]).toContain('New mails and chat messages that Distill read from your accounts.');
      expect(items[2]).toContain('Deferred');
      expect(items[2]).toContain('Distill tries again at the next pass.');
      expect(items[3]).toContain('Waiting (daily limit)');
      expect(items[3]).toContain('The daily limit of the AI is reached or set to 0.');
      const zero = host.querySelector('details.zero-counters') as HTMLElement;
      expect(text(zero.querySelector('summary'))).toBe('No hits (14)');
      expect(Array.from(zero.querySelectorAll('li')).map((item) => text(item))).toContain('Given up');
    });

    it('says in one sentence that no AI call is made while the token usage cannot be stored, and nothing when the gate is open', async () => {
      await open({ ...IDLE, lastPass: lastPass({ counters: { ...ZEROS, llmUnavailable: 4, modelGateCause: 'UsageNotRecordable' } }) });

      expect(text(host.querySelector('.last-pass .model-gate'))).toBe(
        'The token usage cannot be stored; Distill makes no AI calls until the database accepts writes again. The messages wait meanwhile. Check the disk space, rights and connection of the database; the next pass tries again by itself.',
      );
    });

    it.each<[string]>([['SomethingNew'], ['toString']])('shows no model gate box for the cause %s this UI does not know', async (cause) => {
      await open({
        ...IDLE,
        lastPass: lastPass({ counters: { ...ZEROS, modelGateCause: cause as PipelinePassCounters['modelGateCause'] } }),
      });

      expect(host.querySelector('.model-gate')).toBeNull();
    });

    it('shows no model gate sentence for a pass with the gate open', async () => {
      await open({ ...IDLE, lastPass: lastPass({ counters: { ...ZEROS, llmUnavailable: 4 } }) });

      expect(host.querySelector('.model-gate')).toBeNull();
    });

    it('speaks of messages, not mails, for the counters that count mails and chat messages alike', async () => {
      await open({
        ...IDLE,
        lastPass: lastPass({
          counters: { ...ZEROS, distilled: 1, deferred: 1, failed: 1, llmUnavailable: 1, skippedForBudget: 1, skippedNoLlm: 1 },
        }),
      });

      const items = counterItems().map((item) => text(item));
      expect(items).toHaveLength(6);
      for (const item of items) {
        expect(item).toContain('messages');
        expect(item).not.toMatch(/\bmails?\b/);
      }
      expect(items.join(' ')).toContain('or, for a chat message, at once when it no longer exists at its source');
    });

    it('explains the notes made without AI in one sentence, right after the summarised ones', async () => {
      await open({ ...IDLE, lastPass: lastPass({ counters: { ...ZEROS, fetched: 5, distilled: 2, notified: 3 } }) });

      const items = counterItems().map((item) => text(item));
      expect(items).toHaveLength(3);
      expect(items[2]).toContain('3');
      expect(items[2]).toContain('Reported without AI');
      expect(items[2]).toContain('because their account is set to "Only notify" or they arrived in that mode');
      expect(items[2]).not.toContain('fixed notice');
    });

    it('shows what the purge of notes older than 90 days did in the last pass, each counter with its sentence', async () => {
      await open({
        ...IDLE,
        lastPass: lastPass({ counters: { ...ZEROS, fetched: 4, notesPurged: 7, referencesRemoved: 5, referencesBared: 2 } }),
      });

      const items = counterItems().map((item) => text(item));
      expect(items).toHaveLength(4);
      expect(items[1]).toContain('7');
      expect(items[1]).toContain('Notes deleted');
      expect(items[1]).toContain('Notes that were 90 days old and were deleted at the end of this pass. Deleted is final.');
      expect(items[2]).toContain('5');
      expect(items[2]).toContain('Message entries removed');
      expect(items[3]).toContain('2');
      expect(items[3]).toContain('Message entries emptied');
      expect(items[3]).toContain('The empty entry stays until Distill will certainly not fetch the mail again');
    });

    it('folds the purge counters away while they are zero', async () => {
      await open({ ...IDLE, lastPass: lastPass({ counters: { ...ZEROS, fetched: 4 } }) });

      const zero = host.querySelector('details.zero-counters') as HTMLElement;
      const names = Array.from(zero.querySelectorAll('li')).map((item) => text(item));
      expect(names).toEqual(expect.arrayContaining(['Notes deleted', 'Message entries removed', 'Message entries emptied']));
    });

    it('says that a pass reads chat accounts too', async () => {
      await open(IDLE);

      expect(text(host.querySelector('#run-intro'))).toContain('all enabled mailboxes and chat accounts');
    });

    it('says that nothing happened when every counter is zero', async () => {
      await open({ ...IDLE, lastPass: lastPass() });

      expect(counterItems()).toHaveLength(0);
      expect(text(host.querySelector('.last-pass'))).toContain('Distill read or processed no message in this pass');
    });

    it('explains why there are no counters for a pass that did not run to the end', async () => {
      await open({ ...IDLE, lastPass: lastPass({ outcome: 'Cancelled', counters: null }) });

      expect(text(host.querySelector('.last-pass'))).toContain('cancelled');
      expect(text(host.querySelector('.last-pass'))).toContain('did not run to the end');
      expect(host.querySelector('.counter-list')).toBeNull();
    });

    it('has a refresh button with an accessible name that reads the status again', async () => {
      await open(IDLE);

      const button = host.querySelector('app-refresh-button button') as HTMLButtonElement;
      expect(button.getAttribute('aria-label')).toBe('Reload the status');
      button.click();
      http.expectOne(STATUS_URL).flush(IDLE);
    });
  });

  describe('the mailboxes', () => {
    it('shows name, last sync and state in plain words, with the type name of an unknown error only as small print', async () => {
      await open(IDLE, [
        account(),
        account({ id: 'a-2', displayName: 'Arbeit', lastSyncUtc: null }),
        account({ id: 'a-3', displayName: 'Microsoft', authKind: 'MicrosoftOAuth', needsSignIn: true }),
        account({ id: 'a-4', displayName: 'Alt', lastError: 'ImapProtocolException' }),
        account({ id: 'a-5', displayName: 'Cloud', lastError: 'MicrosoftSignInUnreachable' }),
      ]);

      const rows = mailboxRows().map((row) => cells(row));
      expect(rows[0]).toEqual(['Privat', 'Mail with password', formatTimestamp('2026-11-26T09:00:00Z', 'en'), 'OK']);
      expect(rows[1]).toEqual(['Arbeit', 'Mail with password', 'never', 'not read yet']);
      expect(rows[2][1]).toBe('Mail with Microsoft');
      expect(rows[3][2]).toBe(`${formatTimestamp('2026-11-26T09:00:00Z', 'en')}, without success`);
      expect(rows[2][3]).toBe('New sign-in needed');
      expect(rows[3][3]).toBe('Distill could not read this account at the last pass. Error type (for support): ImapProtocolException');
      expect(rows[4][3]).toBe('Microsoft could not be reached at the last pass');
      const small = mailboxRows()[3].querySelector('small.error-detail') as HTMLElement;
      expect(text(small)).toBe('Error type (for support): ImapProtocolException');
      expect(text(mailboxRows()[3].querySelector('.state'))).toBe('Distill could not read this account at the last pass.');
    });

    it('names the kind of an account this UI does not know neutrally', async () => {
      await open(IDLE, [account({ id: 'x-1', displayName: 'Neu', kind: 'Teams' as SourceAccountSummary['kind'], authKind: 'MicrosoftOAuth' })]);

      expect(mailboxRows().map((row) => cells(row))[0][1]).toBe('Unknown kind of account');
    });

    it('lists a Slack account like a mailbox, in Slack words, and a warning without "without success"', async () => {
      await open(IDLE, [
        account({ id: 's-1', displayName: 'Team', kind: 'Slack', authKind: 'SlackUserToken', host: 'team.slack.com', userName: 'anna', folder: '', lastError: 'SlackRateLimited' }),
        account({ id: 's-2', displayName: 'Team 2', kind: 'Slack', authKind: 'SlackUserToken', needsSignIn: true, lastError: 'SignInRequired' }),
      ]);

      const rows = mailboxRows().map((row) => cells(row));
      expect(rows[0][0]).toBe('Team');
      expect(rows[0][1]).toBe('Slack');
      expect(rows[0][2]).toBe(formatTimestamp('2026-11-26T09:00:00Z', 'en'));
      expect(rows[0][3]).toContain('At the last pass Slack slowed Distill down, or reading this account took too long.');
      expect(rows[1][3]).toBe('Needs reconnecting: renew the key of this account in the settings, section "Accounts"');
    });

    it('never shows the raw team id of a Slack account: its workspace address, or the word for it', async () => {
      await open(IDLE, [
        account({ id: 's-1', displayName: '', kind: 'Slack', authKind: 'SlackUserToken', host: 'team-muster.slack.com' }),
        account({ id: 's-2', displayName: 'T0999ABCDE', kind: 'Slack', authKind: 'SlackUserToken', host: '' }),
      ]);

      const rows = mailboxRows().map((row) => cells(row));
      expect(rows[0][0]).toBe('team-muster.slack.com');
      expect(rows[1][0]).toBe('Slack workspace');
      expect(text(host.querySelector('.mailboxes'))).not.toMatch(/T0123ABCD|T0999ABCDE/);
    });

    it('names the column of the kind like the accounts page', async () => {
      await open(IDLE, [account()]);

      const headers = Array.from(host.querySelectorAll('.mailboxes-table thead th')).map((header) => text(header));
      expect(headers).toEqual(['Name', 'Kind and sign-in', 'Last attempt', 'State']);
    });

    it('says plainly that no mailbox is set up', async () => {
      await open(IDLE, []);

      expect(text(host.querySelector('.mailboxes'))).toContain('No account is set up yet');
    });

    it('reads the mailboxes again when a pass has ended', async () => {
      await open(RUNNING, [account({ lastSyncUtc: null })]);
      wait.elapse();
      http.expectOne(STATUS_URL).flush({ ...IDLE, lastPass: lastPass() });
      http.expectOne(ACCOUNTS_URL).flush([account({ lastSyncUtc: '2026-11-26T10:02:10Z' })]);
      await settle();

      expect(cells(mailboxRows()[0])[2]).toBe(formatTimestamp('2026-11-26T10:02:10Z', 'en'));
    });

    it('names a failed mailbox list in an alert and lets the reader try again', async () => {
      await create();
      http.expectOne(ACCOUNTS_URL).flush(null, { status: 500, statusText: 'Server Error' });
      http.expectOne(STATUS_URL).flush(IDLE);
      await settle();

      expect(text(host.querySelector('.mailboxes-error'))).toContain(translate.instant('errors.generic'));
      expect(host.querySelector('.mailboxes-error')?.getAttribute('role')).toBe('alert');
      expect(text(host.querySelector('.mailboxes'))).not.toContain('No account is set up yet');

      (host.querySelector('button.reload-mailboxes') as HTMLButtonElement).click();
      http.expectOne(ACCOUNTS_URL).flush([account()]);
      await settle();
      expect(mailboxRows()).toHaveLength(1);
      expect(host.querySelector('.mailboxes-error')).toBeNull();
    });
  });
});
