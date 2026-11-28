// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { CLOCK } from '../../../application/polling/clock.token';
import { WAIT } from '../../../application/polling/wait.token';
import { StorageKeys } from '../../../domain/constants/storage-keys.constants';
import { PipelineOutcome } from '../../../domain/models/pipeline/pipeline-outcome.type';
import {
  ACCOUNTS_URL,
  answerReadiness,
  answerTiles,
  BULK_URL,
  dashboardAccount,
  dashboardNote,
  dashboardStatus,
  DashboardAnswers,
  deadlineRequest,
  FAILED_URL,
  newestRequest,
  pagedOf,
  SETTINGS_URL,
  STATUS_URL,
} from '../../../testing/dashboard.testing';
import { modelOf, providerOf } from '../../../testing/ai-settings.testing';
import { settle, textOf } from '../../../testing/dom.testing';
import { ManualWait } from '../../../testing/manual-wait.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { DashboardComponent } from './dashboard.component';

@Component({ selector: 'app-page-stub', template: '' })
class PageStubComponent {}

const NOW = new Date(2026, 10, 28, 12, 0).getTime();

describe('DashboardComponent', () => {
  let fixture: ComponentFixture<DashboardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let wait: ManualWait;
  let now: number;

  const create = async (modelReady = false): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [DashboardComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([{ path: '**', component: PageStubComponent }]),
        englishTranslation(),
        { provide: WAIT, useValue: wait.wait },
        { provide: CLOCK, useValue: () => now },
      ],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(DashboardComponent);
    host = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();
    if (modelReady) answerReadiness(http, [providerOf()], [modelOf({ isDefault: true })]);
    else answerReadiness(http);
  };

  const open = async (answers: DashboardAnswers = {}, status = dashboardStatus()): Promise<void> => {
    await create();
    answerTiles(http, answers);
    http.expectOne(STATUS_URL).flush(status);
    await settle(fixture);
  };

  const tile = (name: string): HTMLElement => host.querySelector(`.tile-${name}`) as HTMLElement;
  const button = (selector: string): HTMLButtonElement => host.querySelector(selector) as HTMLButtonElement;

  beforeEach(() => {
    localStorage.clear();
    wait = new ManualWait();
    now = NOW;
  });

  afterEach(() => {
    http.verify({ ignoreCancelled: true });
    vi.restoreAllMocks();
    localStorage.clear();
    document.documentElement.removeAttribute('lang');
  });

  it('says "Loading" in a live region of each tile until its answer is in', async () => {
    await create();
    fixture.detectChanges();

    const statuses = Array.from(host.querySelectorAll('.tile-status'));
    expect(statuses.length).toBe(6);
    expect(statuses.every((status) => status.getAttribute('aria-live') === 'polite' && textOf(status) === 'Loading …')).toBe(true);

    answerTiles(http);
    http.expectOne(STATUS_URL).flush(dashboardStatus());
    await settle(fixture);

    expect(Array.from(host.querySelectorAll('.tile-status')).map((status) => textOf(status))).toEqual(['', '', '', '', '', '']);
  });

  it('heads every tile with a link to its page', async () => {
    await open();

    const links = Array.from(host.querySelectorAll('.tile-title a')).map((link) => link.getAttribute('href'));
    expect(links).toEqual(['/notes?sort=Received', '/notes?deadline=yes', '/run', '/mailboxes', '/messages', '/ai-settings']);
    expect(textOf(host.querySelector('h1'))).toBe('Overview');
  });

  describe('the tile "new"', () => {
    const fresh = [
      dashboardNote('a', new Date(NOW - 3600000).toISOString(), { importance: 2, topic: 'Lunch' }),
      dashboardNote('b', new Date(NOW - 7200000).toISOString(), { importance: 5, topic: 'Invoice' }),
      dashboardNote('c', new Date(NOW - 5 * 86400000).toISOString(), { importance: 5, topic: 'Old' }),
    ];

    it('counts the last 24 hours without a mark and lists the most important new notes first', async () => {
      await open({ newest: pagedOf(fresh) });

      expect(textOf(tile('new').querySelector('.mark-since'))).toBe('in the last 24 hours');
      expect(textOf(tile('new').querySelector('.new-count'))).toBe('New notes: 2');
      expect(textOf(tile('new').querySelector('.new-high'))).toBe('Important among them (4–5): 1');
      const items = Array.from(tile('new').querySelectorAll('.top-note'));
      expect(items.map((item) => textOf(item.querySelector('.top-topic')))).toEqual(['Invoice', 'Lunch']);
      expect(textOf(items[0].querySelector('.importance'))).toBe('Importance 5');
      expect(items[0].querySelector('app-account-icon svg')).not.toBeNull();
      expect(items[0].getAttribute('href')).toBe('/notes?sort=Received');
    });

    it('names the date of a remembered mark and does not move it when the page opens', async () => {
      const mark = new Date(NOW - 90 * 60000).toISOString();
      localStorage.setItem(StorageKeys.NOTES_SEEN_UNTIL, mark);

      await open({ newest: pagedOf(fresh) });

      expect(textOf(tile('new').querySelector('.mark-since'))).toMatch(/^since \d{2}\/\d{2}, \d{2}:\d{2}/);
      expect(textOf(tile('new').querySelector('.new-count'))).toBe('New notes: 1');
      expect(localStorage.getItem(StorageKeys.NOTES_SEEN_UNTIL)).toBe(mark);
    });

    it('says "more than 100" when all 100 newest notes are new', async () => {
      const many = Array.from({ length: 100 }, (_, index) => dashboardNote(`n${index}`, new Date(NOW - 60000).toISOString()));

      await open({ newest: pagedOf(many, 140) });

      expect(textOf(tile('new').querySelector('.new-count'))).toBe('New notes: more than 100');
      expect(tile('new').querySelectorAll('.top-note').length).toBe(5);
    });

    it('moves the mark to now on "Mark as seen" and then says "Nothing new."', async () => {
      await open({ newest: pagedOf(fresh) });

      now = NOW + 1000;
      button('.mark-seen').click();
      await settle(fixture);

      expect(localStorage.getItem(StorageKeys.NOTES_SEEN_UNTIL)).toBe(new Date(NOW + 1000).toISOString());
      expect(textOf(tile('new').querySelector('.tile-empty'))).toBe('Nothing new.');
      expect(tile('new').querySelector('.top-note')).toBeNull();
    });

    it('moves the mark and opens the notes newest first on "View new notes"', async () => {
      await open({ newest: pagedOf(fresh) });
      const router = TestBed.inject(Router);

      button('.open-new').click();
      await settle(fixture);

      expect(localStorage.getItem(StorageKeys.NOTES_SEEN_UNTIL)).toBe(new Date(NOW).toISOString());
      expect(router.url).toBe('/notes?sort=Received');
    });

    it('shows an error only in its own tile, with a retry', async () => {
      await create();
      newestRequest(http).flush(null, { status: 500, statusText: 'Server Error' });
      deadlineRequest(http).flush(pagedOf([]));
      http.expectOne(ACCOUNTS_URL).flush([dashboardAccount()]);
      http.expectOne((request) => request.url === BULK_URL).flush(pagedOf([], 3));
      http.expectOne((request) => request.url === FAILED_URL).flush(pagedOf([], 1));
      http.expectOne(SETTINGS_URL).flush({ noteLanguage: 'en', dailyTokenBudget: 1000, tokensUsedToday: 10 });
      http.expectOne(STATUS_URL).flush(dashboardStatus());
      await settle(fixture);

      expect(textOf(tile('new').querySelector('.tile-error'))).toContain('That did not work. Please try again.');
      expect(host.querySelectorAll('.tile-error').length).toBe(1);
      expect(tile('new').querySelector('.tile-error')?.getAttribute('role')).toBe('status');
      expect(host.querySelector('[role="alert"]')).toBeNull();
      expect(textOf(tile('queue').querySelector('.queue-waiting'))).toBe('Important and waiting: 3');

      (tile('new').querySelector('.tile-error button') as HTMLButtonElement).click();
      newestRequest(http).flush(pagedOf([]));
      deadlineRequest(http).flush(pagedOf([]));
      await settle(fixture);

      expect(textOf(tile('new').querySelector('.tile-empty'))).toBe('Nothing new.');
    });
  });

  it('counts overdue and due-today deadlines like the note cards', async () => {
    await open({
      deadlines: pagedOf([
        dashboardNote('o1', '2026-11-20T08:00:00Z', { deadline: '2026-11-26' }),
        dashboardNote('o2', '2026-11-20T08:00:00Z', { deadline: '2026-11-27' }),
        dashboardNote('t', '2026-11-20T08:00:00Z', { deadline: '2026-11-28' }),
        dashboardNote('l', '2026-11-20T08:00:00Z', { deadline: '2026-12-02' }),
      ]),
    });

    expect(textOf(tile('deadlines').querySelector('.deadline-overdue'))).toBe('Overdue: 2');
    expect(textOf(tile('deadlines').querySelector('.deadline-today'))).toBe('Due today: 1');
    expect(tile('deadlines').querySelector('.tile-note')).toBeNull();
  });

  describe('the tile "reading"', () => {
    it('says what the last pass did and when the next is about due', async () => {
      now = Date.parse('2026-11-28T10:05:00Z');
      await open();

      expect(textOf(tile('run').querySelector('.run-last'))).toMatch(/^Last pass: .+, completed$/);
      expect(textOf(tile('run').querySelector('.run-counts'))).toBe('Read: 12, notes made: 5');
      expect(textOf(tile('run').querySelector('.run-next'))).toMatch(/^Next pass around /);
    });

    it('says a pass is running', async () => {
      await open({}, dashboardStatus({ running: true, runningSinceUtc: '2026-11-28T10:15:00Z' }));

      expect(textOf(tile('run').querySelector('.run-running'))).toMatch(/^A pass has been running since /);
    });

    it('says there was no pass since the start after a restart', async () => {
      await open({}, dashboardStatus({ lastPass: null }));

      expect(textOf(tile('run').querySelector('.run-none'))).toBe('No pass yet since the start.');
      expect(textOf(tile('run').querySelector('.run-next'))).toBe('Automatic pass every 15 minutes');
    });

    it('says a failed pass in plain words and an unknown outcome neutrally, never raw', async () => {
      const failed = dashboardStatus();
      await open({}, { ...failed, lastPass: failed.lastPass && { ...failed.lastPass, outcome: 'Failed', counters: null } });

      expect(textOf(tile('run').querySelector('.run-last'))).toMatch(/, ended with an error$/);
      expect(tile('run').querySelector('.run-counts')).toBeNull();

      wait.elapse();
      http.expectOne(STATUS_URL).flush({ ...failed, lastPass: failed.lastPass && { ...failed.lastPass, outcome: 'Exploded' as PipelineOutcome } });
      await settle(fixture);

      expect(textOf(tile('run').querySelector('.run-last'))).toMatch(/, outcome unknown$/);
      expect(textOf(tile('run'))).not.toContain('Exploded');
    });

    it('says the automatic pass is off', async () => {
      await open({}, dashboardStatus({ pollingEnabled: false }));

      expect(textOf(tile('run').querySelector('.run-next'))).toBe('Automatic pass off');
    });

    it('reads the other tiles again once a new pass has finished', async () => {
      await open({ newest: pagedOf([]) });
      expect(textOf(tile('new').querySelector('.tile-empty'))).toBe('Nothing new.');

      wait.elapse();
      const later = dashboardStatus();
      http.expectOne(STATUS_URL).flush({ ...later, lastPass: later.lastPass && { ...later.lastPass, finishedUtc: '2026-11-28T11:30:00Z' } });
      answerTiles(http, { newest: pagedOf([dashboardNote('z', new Date(NOW - 60000).toISOString(), { topic: 'Fresh' })]) });
      await settle(fixture);

      expect(textOf(tile('new').querySelector('.new-count'))).toBe('New notes: 1');
    });
  });

  describe('the tile "accounts"', () => {
    it('names each account with its last read and its state in plain words, never a raw error value', async () => {
      await open({
        accounts: [
          dashboardAccount({ id: 'ok', displayName: 'Private' }),
          dashboardAccount({ id: 'sign', displayName: 'Work', authKind: 'MicrosoftOAuth', needsSignIn: true }),
          dashboardAccount({ id: 'err', displayName: 'Club', lastError: 'AuthenticationException' }),
          dashboardAccount({ id: 'off', displayName: 'Old', isEnabled: false, lastSyncUtc: null }),
          dashboardAccount({
            id: 'tg',
            displayName: 'Telegram',
            kind: 'Telegram',
            authKind: 'TelegramSession',
            aiAllowed: false,
            processingMode: 'NotifyOnly',
            lastError: 'TelegramFloodWait',
          }),
        ],
      });

      const rows = Array.from(tile('accounts').querySelectorAll('.account-row'));
      expect(rows.map((row) => textOf(row.querySelector('.account-name')))).toEqual(['Private', 'Work', 'Club', 'Old', 'Telegram']);
      expect(rows.map((row) => textOf(row.querySelector('.account-state')))).toEqual([
        'OK',
        'New sign-in needed',
        'At the last pass the sign-in at the mail server did not work. Check the password (many providers need an app password) and the encryption.',
        'switched off, not read',
        'In the last pass Telegram asked Distill to wait. Distill kept what it had read and reads on once the wait is over.',
      ]);
      expect(textOf(rows[0].querySelector('.account-read'))).toMatch(/^Last read: /);
      expect(textOf(rows[3].querySelector('.account-read'))).toBe('Never read yet');
      expect(rows[1].querySelector('.account-state')?.classList.contains('attention')).toBe(true);
      expect(rows[4].querySelector('.account-state')?.classList.contains('attention')).toBe(false);
      expect(rows[4].querySelector('app-account-icon svg')?.getAttribute('data-icon')).not.toBeNull();
      expect(textOf(tile('accounts'))).not.toContain('TelegramFloodWait');
      expect(textOf(tile('accounts'))).not.toContain('AuthenticationException');
    });

    it('shows the states of a Telegram account in Telegram words: a new sign-in, and the three warnings without the attention mark', async () => {
      const telegram = { kind: 'Telegram', authKind: 'TelegramSession', aiAllowed: false, processingMode: 'NotifyOnly' } as const;
      await open({
        accounts: [
          dashboardAccount({ ...telegram, id: 't1', displayName: 'A', needsSignIn: true, lastError: 'SignInRequired' }),
          dashboardAccount({ ...telegram, id: 't2', displayName: 'B', lastError: 'TelegramTimeLimit' }),
          dashboardAccount({ ...telegram, id: 't3', displayName: 'C', lastError: 'TelegramListIncomplete' }),
        ],
      });

      const rows = Array.from(tile('accounts').querySelectorAll('.account-row'));
      expect(textOf(rows[0].querySelector('.account-state'))).toContain('Telegram no longer accepts the sign-in of Distill');
      expect(textOf(rows[0].querySelector('.account-state'))).not.toContain('Microsoft');
      expect(rows[0].querySelector('.account-state')?.classList.contains('attention')).toBe(true);
      expect(textOf(rows[1].querySelector('.account-state'))).toContain('reading this account took too long');
      expect(textOf(rows[2].querySelector('.account-state'))).toContain('could not read your chat list to its end');
      expect(rows[1].querySelector('.account-state')?.classList.contains('attention')).toBe(false);
      expect(rows[2].querySelector('.account-state')?.classList.contains('attention')).toBe(false);
      expect(textOf(tile('accounts'))).not.toContain('TelegramListIncomplete');
    });

    it('shows a mailbox that skipped a mail after three failed passes as a warning: its own sentence, no attention mark, no error value', async () => {
      await open({ accounts: [dashboardAccount({ id: 'm1', displayName: 'Work', lastError: 'MailSkippedAfterFailedPasses' })] });

      const state = tile('accounts').querySelector('.account-row .account-state');
      expect(textOf(state)).toBe('A mail could not be processed three times in a row. Distill filed it as failed and reads on. You find it under "Stored and given up", tab "Given up".');
      expect(state?.classList.contains('attention')).toBe(false);
      expect(textOf(tile('accounts'))).not.toContain('MailSkippedAfterFailedPasses');
    });

    it('says when no account is set up', async () => {
      await open({ accounts: [] });

      expect(textOf(tile('accounts').querySelector('.tile-empty'))).toBe('No account set up yet.');
    });
  });

  it('counts the waiting and the given-up messages', async () => {
    await open({ waiting: 1234, failed: 2 });

    expect(textOf(tile('queue').querySelector('.queue-waiting'))).toBe('Important and waiting: 1,234');
    expect(textOf(tile('queue').querySelector('.queue-failed'))).toBe('Given up: 2');
  });

  describe('the tile "AI today"', () => {
    it("shows today's use of the budget and that the default model cannot write notes", async () => {
      await open({ settings: { noteLanguage: 'en', dailyTokenBudget: 200000, tokensUsedToday: 1234 } });

      expect(textOf(tile('ai').querySelector('.ai-used'))).toBe('1,234 of 200,000 tokens used');
      expect(textOf(tile('ai').querySelector('.note-writing-hint'))).toContain('Distill cannot write any notes at the moment');
      expect(tile('ai').querySelector('.ai-ready')).toBeNull();
    });

    it('says that the default model can write notes when it can', async () => {
      await create(true);
      answerTiles(http);
      http.expectOne(STATUS_URL).flush(dashboardStatus());
      await settle(fixture);

      expect(textOf(tile('ai').querySelector('.ai-ready'))).toBe('The default model can write notes.');
      expect(tile('ai').querySelector('.note-writing-hint')).toBeNull();
    });

    it('says the AI is off with a budget of 0', async () => {
      await open({ settings: { noteLanguage: 'en', dailyTokenBudget: 0, tokensUsedToday: 0 } });

      expect(textOf(tile('ai').querySelector('.ai-off'))).toBe('AI off (daily budget 0)');
    });
  });
});
