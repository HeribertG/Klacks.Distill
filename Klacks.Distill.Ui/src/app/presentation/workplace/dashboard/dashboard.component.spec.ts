// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { formatTimeOfDate } from '../../../domain/helpers/date-format.helper';
import { LanguageService } from '../../../application/preferences/language.service';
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
  writtenRequest,
  pagedOf,
  SETTINGS_URL,
  START_URL,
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
const HOUR = 3600000;
const TILE_COUNT = 8;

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
  const ringOf = (name: string): HTMLElement => tile(name).querySelector('app-ring-gauge [role="img"]') as HTMLElement;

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
    expect(statuses.length).toBe(TILE_COUNT);
    expect(statuses.every((status) => status.getAttribute('aria-live') === 'polite' && textOf(status) === 'Loading …')).toBe(true);

    answerTiles(http);
    http.expectOne(STATUS_URL).flush(dashboardStatus());
    await settle(fixture);

    expect(Array.from(host.querySelectorAll('.tile-status')).map((status) => textOf(status))).toEqual(Array(TILE_COUNT).fill(''));
  });

  it('heads every tile with a link to its page', async () => {
    await open();

    const links = Array.from(host.querySelectorAll('.tile-title a')).map((link) => link.getAttribute('href'));
    expect(links).toEqual([
      '/notes?sort=Received',
      '/notes?deadline=yes',
      '/messages',
      '/settings',
      '/run',
      '/notes?sort=Received&state=All',
      '/notes?sort=Received',
      '/settings#accounts',
    ]);
    expect(textOf(host.querySelector('h1'))).toBe('Overview');
  });

  it('gives every command icon a tooltip and an accessible name', async () => {
    await open({ newest: pagedOf([dashboardNote('a', new Date(NOW - HOUR).toISOString())]) });

    const commands = Array.from(host.querySelectorAll('.icon-btn'));
    expect(commands.length).toBeGreaterThan(0);
    expect(commands.every((command) => !!command.getAttribute('title') && command.getAttribute('title') === command.getAttribute('aria-label'))).toBe(true);
    expect(commands.every((command) => textOf(command) === '')).toBe(true);
  });

  describe('the tile "new notes"', () => {
    const fresh = [
      dashboardNote('a', new Date(NOW - HOUR).toISOString(), { importance: 2, topic: 'Lunch' }),
      dashboardNote('b', new Date(NOW - 2 * HOUR).toISOString(), { importance: 5, topic: 'Invoice' }),
      dashboardNote('c', new Date(NOW - 5 * 24 * HOUR).toISOString(), { importance: 5, topic: 'Old' }),
    ];

    it('shows the number of the last 24 hours without a mark', async () => {
      await open({ newest: pagedOf(fresh) });

      expect(textOf(tile('new').querySelector('.new-count'))).toBe('2');
      expect(textOf(tile('new').querySelector('.mark-since'))).toBe('in the last 24 hours');
      expect(tile('new').querySelector('.hero')?.classList.contains('calm')).toBe(false);
    });

    it('names the date of a remembered mark and does not move it when the page opens', async () => {
      const mark = new Date(NOW - 90 * 60000).toISOString();
      localStorage.setItem(StorageKeys.NOTES_SEEN_UNTIL, mark);

      await open({ newest: pagedOf(fresh) });

      expect(textOf(tile('new').querySelector('.mark-since'))).toMatch(/^since \d{2}\/\d{2}, \d{2}:\d{2}/);
      expect(textOf(tile('new').querySelector('.new-count'))).toBe('1');
      expect(localStorage.getItem(StorageKeys.NOTES_SEEN_UNTIL)).toBe(mark);
    });

    it('shows "100+" when all 100 newest notes are new, never a plain 100', async () => {
      const many = Array.from({ length: 100 }, (_, index) => dashboardNote(`n${index}`, new Date(NOW - 60000).toISOString()));

      await open({ newest: pagedOf(many, 140) });

      expect(textOf(tile('new').querySelector('.new-count'))).toBe('100+');
      expect(tile('importance').querySelectorAll('.top-note').length).toBe(5);
      expect(textOf(tile('importance').querySelector('.importance-partial'))).toBe('Counted from the newest 100 notes');
    });

    it('moves the mark to now on "Mark as seen" and then shows the calm empty look', async () => {
      await open({ newest: pagedOf(fresh) });

      now = NOW + 1000;
      button('.mark-seen').click();
      await settle(fixture);

      expect(localStorage.getItem(StorageKeys.NOTES_SEEN_UNTIL)).toBe(new Date(NOW + 1000).toISOString());
      expect(textOf(tile('new').querySelector('.tile-empty'))).toBe('Nothing new.');
      expect(tile('new').querySelector('.hero')?.classList.contains('calm')).toBe(true);
      expect(tile('new').querySelector('.mark-seen')).toBeNull();
      expect(tile('importance').querySelector('.top-note')).toBeNull();
    });

    it('moves the mark and opens the notes newest first on "View new notes"', async () => {
      await open({ newest: pagedOf(fresh) });
      const router = TestBed.inject(Router);

      expect(button('.open-new').getAttribute('aria-label')).toBe('View new notes');
      button('.open-new').click();
      await settle(fixture);

      expect(localStorage.getItem(StorageKeys.NOTES_SEEN_UNTIL)).toBe(new Date(NOW).toISOString());
      expect(router.url).toBe('/notes?sort=Received');
    });

    it('shows an error in the tiles of the open notes only, not in the chart of every state, with a retry icon', async () => {
      await create();
      newestRequest(http).flush(null, { status: 500, statusText: 'Server Error' });
      deadlineRequest(http).flush(pagedOf([]));
      writtenRequest(http).flush(pagedOf([]));
      http.expectOne(ACCOUNTS_URL).flush([dashboardAccount()]);
      http.expectOne((request) => request.url === BULK_URL).flush(pagedOf([], 3));
      http.expectOne((request) => request.url === FAILED_URL).flush(pagedOf([], 1));
      http.expectOne(SETTINGS_URL).flush({ noteLanguage: 'en', dailyTokenBudget: 1000, tokensUsedToday: 10 });
      http.expectOne(STATUS_URL).flush(dashboardStatus());
      await settle(fixture);

      expect(textOf(tile('new').querySelector('.tile-error'))).toContain('That did not work. Please try again.');
      expect(['new', 'importance'].every((name) => tile(name).querySelector('.tile-error') !== null)).toBe(true);
      expect(host.querySelectorAll('.tile-error').length).toBe(2);
      expect(tile('chart').querySelector('.tile-error')).toBeNull();
      expect(tile('new').querySelector('.tile-error')?.getAttribute('role')).toBe('status');
      expect(host.querySelector('[role="alert"]')).toBeNull();
      expect(textOf(tile('queue').querySelector('.queue-waiting'))).toBe('3');
      const retry = tile('new').querySelector('.tile-retry') as HTMLButtonElement;
      expect(retry.getAttribute('title')).toBe('Load again');

      retry.click();
      newestRequest(http).flush(pagedOf([]));
      deadlineRequest(http).flush(pagedOf([]));
      writtenRequest(http).flush(pagedOf([]));
      await settle(fixture);

      expect(textOf(tile('new').querySelector('.tile-empty'))).toBe('Nothing new.');
      expect(host.querySelectorAll('.tile-error').length).toBe(0);
    });
  });

  describe('the tile "deadlines"', () => {
    it('counts due today and overdue like the note cards, with a red pill for the overdue', async () => {
      await open({
        deadlines: pagedOf([
          dashboardNote('o1', '2026-11-20T08:00:00Z', { deadline: '2026-11-26' }),
          dashboardNote('o2', '2026-11-20T08:00:00Z', { deadline: '2026-11-27' }),
          dashboardNote('t', '2026-11-20T08:00:00Z', { deadline: '2026-11-28' }),
          dashboardNote('l', '2026-11-20T08:00:00Z', { deadline: '2026-12-02' }),
        ]),
      });

      expect(textOf(tile('deadlines').querySelector('.deadline-due'))).toBe('3');
      expect(textOf(tile('deadlines').querySelector('.deadline-overdue'))).toBe('2 overdue');
      expect(tile('deadlines').querySelector('.tile-note')).toBeNull();
    });

    it('shows no pill without overdue deadlines and says when it counted only part of them', async () => {
      await open({ deadlines: pagedOf([dashboardNote('t', '2026-11-20T08:00:00Z', { deadline: '2026-11-28' })], 250) });

      expect(tile('deadlines').querySelector('.deadline-overdue')).toBeNull();
      expect(textOf(tile('deadlines').querySelector('.tile-note'))).toBe('Counted in the first 1 notes with a deadline.');
    });

    it('shows its own error with a retry', async () => {
      await create();
      newestRequest(http).flush(pagedOf([]));
      deadlineRequest(http).flush(null, { status: 500, statusText: 'Server Error' });
      writtenRequest(http).flush(pagedOf([]));
      http.expectOne(ACCOUNTS_URL).flush([]);
      http.expectOne((request) => request.url === BULK_URL).flush(pagedOf([]));
      http.expectOne((request) => request.url === FAILED_URL).flush(pagedOf([]));
      http.expectOne(SETTINGS_URL).flush({ noteLanguage: 'en', dailyTokenBudget: 1000, tokensUsedToday: 10 });
      http.expectOne(STATUS_URL).flush(dashboardStatus());
      await settle(fixture);

      expect(host.querySelectorAll('.tile-error').length).toBe(1);
      (tile('deadlines').querySelector('.tile-retry') as HTMLButtonElement).click();
      newestRequest(http).flush(pagedOf([]));
      deadlineRequest(http).flush(pagedOf([]));
      writtenRequest(http).flush(pagedOf([]));
      await settle(fixture);

      expect(textOf(tile('deadlines').querySelector('.deadline-due'))).toBe('0');
      expect(tile('deadlines').querySelector('.hero')?.classList.contains('calm')).toBe(true);
    });
  });

  describe('the tile "queue"', () => {
    it('shows the waiting messages and a red pill to the given up ones', async () => {
      await open({ waiting: 1234, failed: 2 });

      expect(textOf(tile('queue').querySelector('.queue-waiting'))).toBe('1,234');
      const failed = tile('queue').querySelector('.queue-failed');
      expect(textOf(failed)).toBe('2 given up');
      expect(failed?.getAttribute('href')).toBe('/messages');
    });

    it('shows no pill without given-up messages', async () => {
      await open({ waiting: 0, failed: 0 });

      expect(tile('queue').querySelector('.queue-failed')).toBeNull();
      expect(tile('queue').querySelector('.hero')?.classList.contains('calm')).toBe(true);
    });

    it('shows its own error with a retry', async () => {
      await create();
      newestRequest(http).flush(pagedOf([]));
      deadlineRequest(http).flush(pagedOf([]));
      writtenRequest(http).flush(pagedOf([]));
      http.expectOne(ACCOUNTS_URL).flush([]);
      http.expectOne((request) => request.url === BULK_URL).flush(pagedOf([], 3));
      http.expectOne((request) => request.url === FAILED_URL).error(new ProgressEvent('error'));
      http.expectOne(SETTINGS_URL).flush({ noteLanguage: 'en', dailyTokenBudget: 1000, tokensUsedToday: 10 });
      http.expectOne(STATUS_URL).flush(dashboardStatus());
      await settle(fixture);

      expect(tile('queue').querySelector('.tile-error')).not.toBeNull();
      (tile('queue').querySelector('.tile-retry') as HTMLButtonElement).click();
      http.expectOne((request) => request.url === BULK_URL).flush(pagedOf([], 3));
      http.expectOne((request) => request.url === FAILED_URL).flush(pagedOf([], 0));
      await settle(fixture);

      expect(textOf(tile('queue').querySelector('.queue-waiting'))).toBe('3');
    });
  });

  describe('the tile "AI today"', () => {
    it('shows the use of the budget as a green ring below 80 % and that the default model cannot write notes', async () => {
      await open({ settings: { noteLanguage: 'en', dailyTokenBudget: 200000, tokensUsedToday: 1234, startGreeting: 'Model' } });

      expect(ringOf('ai').classList.contains('tone-ok')).toBe(true);
      expect(ringOf('ai').getAttribute('aria-label')).toBe('1% of the daily token budget used today');
      expect(textOf(tile('ai').querySelector('.ring-value'))).toBe('1%');
      expect(textOf(tile('ai').querySelector('.ai-used'))).toBe('1,234 of 200,000 tokens used');
      expect(textOf(tile('ai').querySelector('.note-writing-hint'))).toContain('Distill cannot write any notes at the moment');
      expect(tile('ai').querySelector('.ai-ready')).toBeNull();
    });

    it('turns amber from 80 % and red from 100 %, with the real percent', async () => {
      await open({ settings: { noteLanguage: 'en', dailyTokenBudget: 1000, tokensUsedToday: 1500, startGreeting: 'Model' } });

      expect(ringOf('ai').classList.contains('tone-danger')).toBe(true);
      expect(textOf(tile('ai').querySelector('.ring-value'))).toBe('150%');
    });

    it('says that the default model can write notes when it can', async () => {
      await create(true);
      answerTiles(http);
      http.expectOne(STATUS_URL).flush(dashboardStatus());
      await settle(fixture);

      expect(textOf(tile('ai').querySelector('.ai-ready'))).toBe('The default model can write notes.');
      expect(tile('ai').querySelector('.note-writing-hint')).toBeNull();
    });

    it('shows a grey ring "AI off" with a budget of 0', async () => {
      await open({ settings: { noteLanguage: 'en', dailyTokenBudget: 0, tokensUsedToday: 0, startGreeting: 'Model' } });

      expect(ringOf('ai').classList.contains('tone-off')).toBe(true);
      expect(ringOf('ai').getAttribute('aria-label')).toBe('AI off (daily budget 0)');
      expect(textOf(tile('ai').querySelector('.ring-value'))).toBe('AI off');
      expect(tile('ai').querySelector('.arc')).toBeNull();
      expect(tile('ai').querySelector('.ai-used')).toBeNull();
    });
  });

  describe('the tile "pass"', () => {
    it('stands still as "ready" with the time of the next pass beside it, and a green dot for a completed last pass', async () => {
      now = Date.parse('2026-11-28T10:11:00Z');
      await open();

      expect(textOf(tile('run').querySelector('.ring-value'))).toBe('ready');
      expect(tile('run').querySelector('.ring-label')).toBeNull();
      expect(ringOf('run').classList.contains('spinning')).toBe(false);
      expect(ringOf('run').getAttribute('aria-label')).toBe('4 minutes until the next pass');
      expect(textOf(tile('run').querySelector('.run-line'))).toBe(`Next pass at ${formatTimeOfDate(new Date('2026-11-28T10:15:00Z'), TestBed.inject(LanguageService).language())}`);
      expect(textOf(tile('run').querySelector('.run-outcome'))).toBe('completed');
      expect(tile('run').querySelector('.run-outcome .dot')?.classList.contains('dot-ok')).toBe(true);
      expect(textOf(tile('run').querySelector('.run-last'))).toMatch(/^Last pass /);
    });

    it('turns the ring while a pass runs, says since when instead of the last outcome, and disables "Read now"', async () => {
      await open({}, dashboardStatus({ running: true, runningSinceUtc: '2026-11-28T10:15:00Z' }));

      expect(textOf(tile('run').querySelector('.ring-value'))).toBe('running');
      expect(ringOf('run').classList.contains('tone-info')).toBe(true);
      expect(ringOf('run').classList.contains('spinning')).toBe(true);
      expect(textOf(tile('run').querySelector('.run-line'))).toContain(formatTimeOfDate(new Date('2026-11-28T10:15:00Z'), TestBed.inject(LanguageService).language()));
      expect(tile('run').querySelector('.run-outcome')).toBeNull();
      expect(textOf(tile('run'))).not.toContain('completed');
      expect(button('.run-now').disabled).toBe(true);
    });

    it('shows the interval when there was no pass since the start', async () => {
      await open({}, dashboardStatus({ lastPass: null }));

      expect(textOf(tile('run').querySelector('.run-none'))).toBe('No pass yet since the start.');
      expect(textOf(tile('run').querySelector('.ring-value'))).toBe('ready');
      expect(ringOf('run').getAttribute('aria-label')).toBe('Automatic pass every 15 minutes');
      expect(textOf(tile('run').querySelector('.run-line'))).toBe('Automatic pass every 15 minutes');
    });

    it('shows a red dot and the outcome in words for a failed pass, and an unknown outcome neutrally, never raw', async () => {
      const failed = dashboardStatus();
      await open({}, { ...failed, lastPass: failed.lastPass && { ...failed.lastPass, outcome: 'Failed', counters: null } });

      expect(textOf(tile('run').querySelector('.run-outcome'))).toBe('ended with an error');
      expect(tile('run').querySelector('.run-outcome .dot')?.classList.contains('dot-danger')).toBe(true);

      wait.elapse();
      http.expectOne(STATUS_URL).flush({ ...failed, lastPass: failed.lastPass && { ...failed.lastPass, outcome: 'Exploded' as PipelineOutcome } });
      await settle(fixture);

      expect(textOf(tile('run').querySelector('.run-outcome'))).toBe('outcome unknown');
      expect(tile('run').querySelector('.run-outcome .dot')?.classList.contains('dot-off')).toBe(true);
      expect(textOf(tile('run'))).not.toContain('Exploded');
    });

    it('shows a grey ring "off" when the automatic pass is off', async () => {
      await open({}, dashboardStatus({ pollingEnabled: false }));

      expect(ringOf('run').classList.contains('tone-off')).toBe(true);
      expect(textOf(tile('run').querySelector('.ring-value'))).toBe('off');
      expect(ringOf('run').getAttribute('aria-label')).toBe('Automatic pass off');
      expect(ringOf('run').classList.contains('spinning')).toBe(false);
    });

    it('shows its own error with a retry', async () => {
      await create();
      answerTiles(http);
      http.expectOne(STATUS_URL).flush(null, { status: 503, statusText: 'Unavailable' });
      await settle(fixture);

      expect(tile('run').querySelector('.tile-error')).not.toBeNull();
      (tile('run').querySelector('.tile-retry') as HTMLButtonElement).click();
      http.expectOne(STATUS_URL).flush(dashboardStatus());
      await settle(fixture);

      expect(tile('run').querySelector('.tile-error')).toBeNull();
      expect(textOf(tile('run').querySelector('.run-outcome'))).toBe('completed');
    });

    it('starts a pass with "Read now" and reads the status at once', async () => {
      await open();
      const runNow = button('.run-now');
      expect(runNow.getAttribute('title')).toBe('Read now');
      expect(runNow.disabled).toBe(false);

      runNow.click();
      await settle(fixture);
      expect(button('.run-now').disabled).toBe(true);
      http.expectOne({ method: 'POST', url: START_URL }).flush(null, { status: 202, statusText: 'Accepted' });
      http.expectOne(STATUS_URL).flush(dashboardStatus({ running: true }));
      await settle(fixture);

      expect(textOf(tile('run').querySelector('.ring-value'))).toBe('running');
      expect(button('.run-now').disabled).toBe(true);
    });

    it('shows the error of a failed start in the pass tile', async () => {
      await open();

      button('.run-now').click();
      http.expectOne(START_URL).flush(null, { status: 500, statusText: 'Server Error' });
      await settle(fixture);

      expect(textOf(tile('run').querySelector('.run-error'))).toBe('That did not work. Please try again.');
      expect(button('.run-now').disabled).toBe(false);
    });

    it('reads the other tiles again once a new pass has finished', async () => {
      await open({ newest: pagedOf([]) });
      expect(textOf(tile('new').querySelector('.tile-empty'))).toBe('Nothing new.');

      wait.elapse();
      const later = dashboardStatus();
      http.expectOne(STATUS_URL).flush({ ...later, lastPass: later.lastPass && { ...later.lastPass, finishedUtc: '2026-11-28T11:30:00Z' } });
      answerTiles(http, { newest: pagedOf([dashboardNote('z', new Date(NOW - 60000).toISOString(), { topic: 'Fresh' })]) });
      await settle(fixture);

      expect(textOf(tile('new').querySelector('.new-count'))).toBe('1');
    });
  });

  describe('the chart of the last 14 days', () => {
    it('shows an error in the chart only when the notes of every state cannot be read, and reads them again on retry', async () => {
      await create();
      newestRequest(http).flush(pagedOf([]));
      writtenRequest(http).flush(null, { status: 500, statusText: 'Server Error' });
      deadlineRequest(http).flush(pagedOf([]));
      http.expectOne(ACCOUNTS_URL).flush([dashboardAccount()]);
      http.expectOne((request) => request.url === BULK_URL).flush(pagedOf([]));
      http.expectOne((request) => request.url === FAILED_URL).flush(pagedOf([]));
      http.expectOne(SETTINGS_URL).flush({ noteLanguage: 'en', dailyTokenBudget: 1000, tokensUsedToday: 10 });
      http.expectOne(STATUS_URL).flush(dashboardStatus());
      await settle(fixture);

      expect(tile('chart').querySelector('.tile-error')).not.toBeNull();
      expect(host.querySelectorAll('.tile-error').length).toBe(1);

      (tile('chart').querySelector('.tile-retry') as HTMLButtonElement).click();
      newestRequest(http).flush(pagedOf([]));
      writtenRequest(http).flush(pagedOf([]));
      deadlineRequest(http).flush(pagedOf([]));
      await settle(fixture);

      expect(tile('chart').querySelector('.tile-error')).toBeNull();
    });

    it('is titled as the notes written, done ones included, and links to the tab of every state', async () => {
      await open({ written: pagedOf([dashboardNote('d', new Date(NOW - HOUR).toISOString(), { state: 'Done', stateReason: 'DoneByYou' })]) });

      const title = tile('chart').querySelector('.tile-title a');
      expect(textOf(title)).toBe('Notes written in the last 14 days');
      expect(title?.getAttribute('href')).toBe('/notes?sort=Received&state=All');
      expect(textOf(tile('chart').querySelector('.bar-value'))).toBe('1');
    });

    it('draws one bar per day with today highlighted and its number', async () => {
      await open({
        written: pagedOf([
          dashboardNote('a', new Date(NOW - HOUR).toISOString()),
          dashboardNote('b', new Date(NOW - 2 * HOUR).toISOString()),
          dashboardNote('c', new Date(NOW - 3 * 24 * HOUR).toISOString()),
        ]),
      });

      expect(tile('chart').querySelectorAll('svg title').length).toBe(14);
      expect(tile('chart').querySelector('.bar.today')).not.toBeNull();
      expect(textOf(tile('chart').querySelector('.bar-value'))).toBe('2');
      expect(tile('chart').querySelector('.bar-unknown')).toBeNull();
      expect(tile('chart').querySelector('.chart-partial')).toBeNull();
    });

    it('draws the days before the oldest listed note as unknown when the page is not complete, and says so once', async () => {
      const recent = Array.from({ length: 100 }, (_, index) => dashboardNote(`n${index}`, new Date(NOW - (index % 3) * 24 * HOUR).toISOString()));

      await open({ written: pagedOf(recent, 400) });

      expect(tile('chart').querySelectorAll('.bar-unknown').length).toBe(11);
      expect(textOf(tile('chart').querySelector('.chart-partial'))).toBe('Counted from the newest 100 notes');
      expect(textOf(tile('chart').querySelector('table tbody tr'))).toContain('not counted');
    });
  });

  describe('the importance of the new notes', () => {
    it('stacks high, middle and low with a legend in words and numbers, and lists the most important first', async () => {
      await open({
        newest: pagedOf([
          dashboardNote('a', new Date(NOW - HOUR).toISOString(), { importance: 2, topic: 'Lunch' }),
          dashboardNote('b', new Date(NOW - 2 * HOUR).toISOString(), { importance: 5, topic: 'Invoice' }),
          dashboardNote('c', new Date(NOW - 3 * HOUR).toISOString(), { importance: 3, topic: 'Meeting' }),
          dashboardNote('d', new Date(NOW - 4 * HOUR).toISOString(), { importance: 4, topic: 'Contract' }),
        ]),
      });

      const stack = tile('importance').querySelector('.stack');
      expect(stack?.getAttribute('role')).toBe('img');
      expect(stack?.getAttribute('aria-label')).toBe('2 high, 1 medium, 1 low');
      expect(Array.from(tile('importance').querySelectorAll('.legend-item')).map((item) => textOf(item))).toEqual(['high 2', 'medium 1', 'low 1']);
      const items = Array.from(tile('importance').querySelectorAll('.top-note'));
      expect(items.map((item) => textOf(item.querySelector('.top-topic')))).toEqual(['Invoice', 'Contract', 'Meeting', 'Lunch']);
      const dot = items[0].querySelector('.importance-dot');
      expect(textOf(dot)).toBe('5');
      expect(dot?.getAttribute('aria-hidden')).toBe('true');
      expect(dot?.classList.contains('importance-high')).toBe(true);
      expect(Array.from(items[0].querySelectorAll('.top-account, .top-topic, .top-importance')).map((part) => textOf(part))).toEqual([
        'Privat:',
        'Invoice',
        ', Importance 5',
      ]);
      expect(tile('importance').querySelector('.importance-partial')).toBeNull();
      expect(items[0].querySelector('app-account-icon svg')?.getAttribute('width')).toBe('26');
      const openLink = items[0].querySelector('.top-open');
      expect(openLink?.getAttribute('href')).toBe('/notes?sort=Received');
      expect(openLink?.getAttribute('aria-label')).toBe('View “Invoice” in the notes');
      expect(textOf(items[0].querySelector('.top-time'))).toMatch(/^\d{1,2}:\d{2}/);
    });

    it('gives each of the most important notes the small open command, or its empty room so the rows keep their layout', async () => {
      const slack = 'https://team.slack.com/archives/D1/p1';
      await open({
        newest: pagedOf([
          dashboardNote('a', new Date(NOW - HOUR).toISOString(), {
            importance: 5,
            topic: 'Chat',
            platform: 'Slack',
            chatContext: 'DirectMessage',
            openUrl: slack,
            openLinkKind: 'Exact',
            openVia: 'Direct',
          }),
          dashboardNote('b', new Date(NOW - 2 * HOUR).toISOString(), { importance: 4, topic: 'Plain' }),
          dashboardNote('c', new Date(NOW - 3 * HOUR).toISOString(), { importance: 3, topic: 'Outlook', openLinkKind: 'Exact', openVia: 'OnRequest' }),
          dashboardNote('d', new Date(NOW - 4 * HOUR).toISOString(), {
            importance: 2,
            topic: 'Mailbox',
            openUrl: 'https://www.gmx.net/mail/',
            openLinkKind: 'Mailbox',
            openVia: 'Direct',
          }),
          dashboardNote('e', new Date(NOW - 5 * HOUR).toISOString(), {
            importance: 1,
            topic: 'Forged',
            openUrl: 'https://evil.example/',
            openLinkKind: 'Mailbox',
            openVia: 'Direct',
          }),
        ]),
      });

      const rows = Array.from(tile('importance').querySelectorAll('.top-note'));
      expect(rows.length).toBe(5);
      expect(rows.every((row) => row.querySelector('app-note-open-button.note-open-compact') !== null)).toBe(true);
      const control = (row: Element): Element | null => row.querySelector('app-note-open-button .open-original-link');
      expect(control(rows[0])?.getAttribute('href')).toBe(slack);
      expect(control(rows[0])?.getAttribute('aria-label')).toBe('Open "Chat" in Slack (new tab)');
      expect(control(rows[0])?.getAttribute('title')).toBe('Open in Slack');
      expect(control(rows[1])).toBeNull();
      expect(control(rows[2])?.tagName).toBe('BUTTON');
      expect(control(rows[3])?.getAttribute('href')).toBe('https://www.gmx.net/mail/');
      expect(control(rows[4])).toBeNull();
      expect(rows.map((row) => row.querySelector('.top-open') !== null)).toEqual([true, true, true, true, true]);
      expect(rows[0].querySelector('app-note-open-button svg')?.getAttribute('width')).toBe('16');
    });

    it('gives a Mastodon note the open command only on the instance of its account', async () => {
      const post = (id: string, accountId: string): ReturnType<typeof dashboardNote> =>
        dashboardNote(id, new Date(NOW - HOUR).toISOString(), {
          platform: 'Mastodon',
          chatContext: 'Mention',
          sourceAccountId: accountId,
          openUrl: 'https://mastodon.example/web/statuses/112233',
          openLinkKind: 'Exact',
          openVia: 'Direct',
        });
      await open({
        newest: pagedOf([post('a', 'm-1'), post('b', 'gone')]),
        accounts: [dashboardAccount({ id: 'm-1', kind: 'Mastodon', authKind: 'MastodonToken', host: 'mastodon.example' })],
      });

      const rows = Array.from(tile('importance').querySelectorAll('.top-note'));
      expect(rows.length).toBe(2);
      const hrefs = rows.map((row) => row.querySelector('app-note-open-button .open-original-link')?.getAttribute('href') ?? null);
      expect(hrefs).toEqual(['https://mastodon.example/web/statuses/112233', null]);
    });

    it('says "Nothing new." without new notes', async () => {
      await open({ newest: pagedOf([]) });

      expect(textOf(tile('importance').querySelector('.tile-empty'))).toBe('Nothing new.');
      expect(tile('importance').querySelector('.stack')).toBeNull();
    });
  });

  describe('the accounts', () => {
    it('shows each account as a large icon with its name, the state colour and the number of its new notes', async () => {
      await open({
        newest: pagedOf([
          dashboardNote('a', new Date(NOW - HOUR).toISOString(), { sourceAccountId: 'ok' }),
          dashboardNote('b', new Date(NOW - HOUR).toISOString(), { sourceAccountId: 'ok' }),
        ]),
        accounts: [
          dashboardAccount({ id: 'ok', displayName: 'Private' }),
          dashboardAccount({ id: 'sign', displayName: 'Work', authKind: 'MicrosoftOAuth', needsSignIn: true }),
          dashboardAccount({ id: 'warn', displayName: 'Mail', lastError: 'MailSkippedAfterFailedPasses' }),
          dashboardAccount({ id: 'off', displayName: 'Old', isEnabled: false, lastSyncUtc: null }),
          dashboardAccount({ id: 'err', displayName: 'Club', lastError: 'AuthenticationException' }),
        ],
      });

      const tiles = Array.from(tile('accounts').querySelectorAll('.account-tile'));
      expect(tiles.map((item) => textOf(item.querySelector('.account-name')))).toEqual(['Private', 'Work', 'Mail', 'Old', 'Club']);
      expect(tiles.map((item) => Array.from(item.querySelector('.status-dot')?.classList ?? []).find((name) => name.startsWith('dot-')))).toEqual([
        'dot-ok',
        'dot-danger',
        'dot-warning',
        'dot-off',
        'dot-danger',
      ]);
      expect(tiles.map((item) => item.querySelector('.status-dot svg')?.getAttribute('data-icon'))).toEqual([
        'check',
        'exclamation',
        'exclamation',
        'minus',
        'exclamation',
      ]);
      expect(textOf(tiles[0].querySelector('.account-count'))).toBe('2');
      expect(tiles[1].querySelector('.account-count')).toBeNull();
      expect(tiles[0].getAttribute('aria-label')).toBe('Private: OK New notes: 2.');
      expect(tiles[0].getAttribute('title')).toBe(tiles[0].getAttribute('aria-label'));
      expect(tiles[1].getAttribute('aria-label')).toBe('Work: New sign-in needed');
      expect(tiles[0].getAttribute('href')).toBe('/settings#accounts');
      expect(tiles[0].querySelector('app-account-icon svg')?.getAttribute('width')).toBe('52');
      expect(tiles[4].getAttribute('aria-label')).not.toContain('AuthenticationException');
    });

    it('says when no account is set up', async () => {
      await open({ accounts: [] });

      expect(textOf(tile('accounts').querySelector('.tile-empty'))).toBe('No account set up yet.');
    });

    it('shows its own error with a retry', async () => {
      await create();
      newestRequest(http).flush(pagedOf([]));
      deadlineRequest(http).flush(pagedOf([]));
      writtenRequest(http).flush(pagedOf([]));
      http.expectOne(ACCOUNTS_URL).flush(null, { status: 500, statusText: 'Server Error' });
      http.expectOne((request) => request.url === BULK_URL).flush(pagedOf([]));
      http.expectOne((request) => request.url === FAILED_URL).flush(pagedOf([]));
      http.expectOne(SETTINGS_URL).flush({ noteLanguage: 'en', dailyTokenBudget: 1000, tokensUsedToday: 10 });
      http.expectOne(STATUS_URL).flush(dashboardStatus());
      await settle(fixture);

      expect(host.querySelectorAll('.tile-error').length).toBe(1);
      (tile('accounts').querySelector('.tile-retry') as HTMLButtonElement).click();
      http.expectOne(ACCOUNTS_URL).flush([dashboardAccount({ displayName: 'Private' })]);
      await settle(fixture);

      expect(textOf(tile('accounts').querySelector('.account-name'))).toBe('Private');
    });
  });
});
