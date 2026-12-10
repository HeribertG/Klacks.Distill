// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { StorageKeys } from '../../domain/constants/storage-keys.constants';
import {
  ACCOUNTS_URL,
  answerReadiness,
  answerTiles,
  BULK_URL,
  dashboardNote,
  dashboardStatus,
  deadlineRequest,
  FAILED_URL,
  newestRequest,
  NOTES_URL,
  pagedOf,
  SETTINGS_URL,
  START_URL,
  STATUS_URL,
  writtenRequest,
} from '../../testing/dashboard.testing';
import { ManualWait } from '../../testing/manual-wait.testing';
import { NoteWritingReadinessService } from '../ai-settings/note-writing-readiness.service';
import { CLOCK } from '../polling/clock.token';
import { WAIT } from '../polling/wait.token';
import { DashboardPageService } from './dashboard-page.service';

const NOW = Date.UTC(2026, 10, 28, 12, 0);
const DAY_MS = 24 * 60 * 60 * 1000;
const POLL_MS = 30000;
const RUNNING_POLL_MS = 5000;

describe('DashboardPageService', () => {
  let http: HttpTestingController;
  let wait: ManualWait;
  let now: number;

  const create = (): DashboardPageService => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        DashboardPageService,
        NoteWritingReadinessService,
        { provide: WAIT, useValue: wait.wait },
        { provide: CLOCK, useValue: () => now },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    return TestBed.inject(DashboardPageService);
  };

  const open = (): DashboardPageService => {
    const service = create();
    service.load();
    answerReadiness(http);
    return service;
  };

  beforeEach(() => {
    localStorage.clear();
    wait = new ManualWait();
    now = NOW;
  });

  afterEach(() => {
    http.verify({ ignoreCancelled: true });
    vi.restoreAllMocks();
    localStorage.clear();
  });

  describe('the seen mark', () => {
    it('counts the last 24 hours as new without a mark', () => {
      const service = open();

      expect(service.seenMark()).toEqual({ sinceMs: NOW - DAY_MS, remembered: false });
      answerTiles(http, {
        newest: pagedOf([dashboardNote('a', '2026-11-28T11:00:00Z'), dashboardNote('b', '2026-11-27T13:00:00Z'), dashboardNote('c', '2026-11-27T11:00:00Z')]),
      });
      http.expectOne(STATUS_URL).flush(dashboardStatus());

      expect(service.newSummary()?.count).toBe(2);
    });

    it('counts the last 24 hours as new when the browser storage cannot be read', () => {
      vi.spyOn(Storage.prototype, 'getItem').mockImplementation(() => {
        throw new Error('blocked');
      });

      const service = create();

      expect(service.seenMark()).toEqual({ sinceMs: NOW - DAY_MS, remembered: false });
    });

    it('uses the remembered mark and never moves it by opening or reloading the page', () => {
      localStorage.setItem(StorageKeys.NOTES_SEEN_UNTIL, '2026-11-28T09:00:00.000Z');
      const service = open();
      answerTiles(http, {
        newest: pagedOf([dashboardNote('a', '2026-11-28T11:00:00Z'), dashboardNote('b', '2026-11-28T08:00:00Z')]),
      });
      http.expectOne(STATUS_URL).flush(dashboardStatus());

      now += 60000;
      service.loadNoteCounts();
      newestRequest(http).flush(pagedOf([dashboardNote('a', '2026-11-28T11:00:00Z')]));
      deadlineRequest(http).flush(pagedOf([]));
      writtenRequest(http).flush(pagedOf([]));

      expect(service.seenMark()).toEqual({ sinceMs: Date.UTC(2026, 10, 28, 9, 0), remembered: true });
      expect(service.newSummary()?.count).toBe(1);
      expect(localStorage.getItem(StorageKeys.NOTES_SEEN_UNTIL)).toBe('2026-11-28T09:00:00.000Z');
    });

    it('moves the mark to now on markSeen, stores it, and then nothing is new', () => {
      const service = open();
      answerTiles(http, { newest: pagedOf([dashboardNote('a', '2026-11-28T11:00:00Z')]) });
      http.expectOne(STATUS_URL).flush(dashboardStatus());
      expect(service.newSummary()?.count).toBe(1);

      now = NOW + 5000;
      service.markSeen();

      expect(localStorage.getItem(StorageKeys.NOTES_SEEN_UNTIL)).toBe(new Date(NOW + 5000).toISOString());
      expect(service.seenMark()).toEqual({ sinceMs: NOW + 5000, remembered: true });
      expect(service.newSummary()?.count).toBe(0);
    });

    it('still moves the mark for this page when the browser storage cannot be written', () => {
      vi.spyOn(Storage.prototype, 'setItem').mockImplementation(() => {
        throw new Error('blocked');
      });
      const service = create();

      service.markSeen();

      expect(service.seenMark()).toEqual({ sinceMs: NOW, remembered: true });
    });
  });

  describe('the tiles', () => {
    it('asks for the newest 100 open notes, the newest 100 notes of every state, the open notes with a deadline and only the totals of the queue', () => {
      const service = open();

      const notes = http.match((request) => request.url === NOTES_URL);
      expect(notes.map((request) => [request.request.params.get('sort'), request.request.params.get('state')])).toEqual([
        ['Received', 'Open'],
        ['Received', 'All'],
        ['Importance', 'Open'],
      ]);
      const [newest, written, deadlines] = notes;
      expect(newest.request.params.get('pageSize')).toBe('100');
      expect(newest.request.params.get('page')).toBe('1');
      expect(written.request.params.get('pageSize')).toBe('100');
      expect(written.request.params.get('page')).toBe('1');
      expect(written.request.params.has('hasDeadline')).toBe(false);
      expect(deadlines.request.params.get('pageSize')).toBe('100');
      expect(deadlines.request.params.get('hasDeadline')).toBe('true');
      written.flush(pagedOf([]));
      const bulk = http.expectOne((request) => request.url === BULK_URL);
      expect(bulk.request.params.get('waitingOnly')).toBe('true');
      expect(bulk.request.params.get('pageSize')).toBe('1');
      const failed = http.expectOne((request) => request.url === FAILED_URL);
      expect(failed.request.params.get('pageSize')).toBe('1');

      newest.flush(pagedOf([]));
      deadlines.flush(pagedOf([]));
      bulk.flush(pagedOf([], 4));
      failed.flush(pagedOf([], 2));
      http.expectOne(ACCOUNTS_URL).flush([]);
      http.expectOne(SETTINGS_URL).flush({ noteLanguage: 'de', dailyTokenBudget: 0, tokensUsedToday: 0 });
      http.expectOne(STATUS_URL).flush(dashboardStatus());

      expect(service.queue.value()).toEqual({ waiting: 4, failed: 2 });
    });

    it('says "more" when all 100 newest notes are new and the API has more', () => {
      const service = open();
      const notes = Array.from({ length: 100 }, (_, index) => dashboardNote(`n${index}`, '2026-11-28T11:00:00Z'));
      answerTiles(http, { newest: pagedOf(notes, 180) });
      http.expectOne(STATUS_URL).flush(dashboardStatus());

      expect(service.newSummary()).toMatchObject({ count: 100, more: true });
    });

    it('counts overdue and due-today deadlines with the clock', () => {
      now = new Date(2026, 10, 28, 10, 0).getTime();
      const service = open();
      answerTiles(http, {
        deadlines: pagedOf([
          dashboardNote('o', '2026-11-20T08:00:00Z', { deadline: '2026-11-27' }),
          dashboardNote('t', '2026-11-20T08:00:00Z', { deadline: '2026-11-28' }),
          dashboardNote('l', '2026-11-20T08:00:00Z', { deadline: '2026-12-01' }),
        ]),
      });
      http.expectOne(STATUS_URL).flush(dashboardStatus());

      expect(service.deadlineCounts()).toEqual({ overdue: 1, today: 1, partial: false });
    });

    it('keeps an error in its own tile: the other tiles still show their answer', () => {
      const service = open();
      newestRequest(http).flush(null, { status: 500, statusText: 'Server Error' });
      deadlineRequest(http).flush(pagedOf([]));
      writtenRequest(http).flush(pagedOf([]));
      http.expectOne(ACCOUNTS_URL).flush([]);
      http.expectOne((request) => request.url === BULK_URL).flush(pagedOf([], 3));
      http.expectOne((request) => request.url === FAILED_URL).error(new ProgressEvent('error'));
      http.expectOne(SETTINGS_URL).flush({ noteLanguage: 'de', dailyTokenBudget: 10, tokensUsedToday: 1 });
      http.expectOne(STATUS_URL).flush(dashboardStatus());

      expect(service.newestNotes.errorKey()).toBe('errors.generic');
      expect(service.newSummary()).toBeNull();
      expect(service.deadlineNotes.errorKey()).toBeNull();
      expect(service.deadlineCounts()).not.toBeNull();
      expect(service.queue.errorKey()).toBe('errors.unreachable');
      expect(service.accounts.errorKey()).toBeNull();
      expect(service.settings.value()?.tokensUsedToday).toBe(1);
      expect(service.statusErrorKey()).toBeNull();
    });
  });

  describe('the pipeline status', () => {
    it('reads the status every 30 seconds, every 5 while a pass runs, and reads the other tiles only once a new pass has finished', () => {
      const service = open();
      answerTiles(http);
      http.expectOne(STATUS_URL).flush(dashboardStatus());

      expect(wait.requested).toEqual([POLL_MS]);
      http.expectNone(ACCOUNTS_URL);

      wait.elapse();
      http.expectOne(STATUS_URL).flush(dashboardStatus({ running: true, runningSinceUtc: '2026-11-28T10:15:00Z' }));
      http.expectNone(ACCOUNTS_URL);
      expect(service.status()?.running).toBe(true);

      wait.elapse();
      const later = dashboardStatus();
      http.expectOne(STATUS_URL).flush({ ...later, lastPass: { ...later.lastPass, finishedUtc: '2026-11-28T10:16:00Z' } });

      answerTiles(http);
      http.expectNone(STATUS_URL);
      expect(wait.requested).toEqual([POLL_MS, RUNNING_POLL_MS, POLL_MS]);
    });

    it('reads the other tiles again when the first pass since the start has finished', () => {
      open();
      answerTiles(http);
      http.expectOne(STATUS_URL).flush(dashboardStatus({ lastPass: null }));

      wait.elapse();
      http.expectOne(STATUS_URL).flush(dashboardStatus());

      answerTiles(http);
    });

    it('says the next pass time, or nothing when the automatic pass is off', () => {
      const service = open();
      answerTiles(http);
      http.expectOne(STATUS_URL).flush(dashboardStatus());
      expect(service.nextPass()).toBe(Date.UTC(2026, 10, 28, 10, 15));

      wait.elapse();
      http.expectOne(STATUS_URL).flush(dashboardStatus({ pollingEnabled: false }));
      expect(service.nextPass()).toBeNull();
    });

    it('shows an error in the status tile and keeps reading after a failed read', () => {
      const service = open();
      answerTiles(http);
      http.expectOne(STATUS_URL).flush(null, { status: 503, statusText: 'Unavailable' });

      expect(service.statusErrorKey()).not.toBeNull();
      expect(wait.pendingCount).toBe(1);

      wait.elapse();
      http.expectOne(STATUS_URL).flush(dashboardStatus());
      expect(service.statusErrorKey()).toBeNull();
    });

    it('ends the polling on a 401 without an error text (the sign-in page takes over)', () => {
      const service = open();
      answerTiles(http);
      http.expectOne(STATUS_URL).flush(null, { status: 401, statusText: 'Unauthorized' });

      expect(service.statusErrorKey()).toBeNull();
      expect(wait.pendingCount).toBe(0);
    });

    it('ends the polling with the page', () => {
      open();
      answerTiles(http);
      http.expectOne(STATUS_URL).flush(dashboardStatus());
      expect(wait.pendingCount).toBe(1);

      TestBed.resetTestingModule();

      expect(wait.pendingCount).toBe(0);
    });
  });
  describe('the counts of the new notes', () => {
    it('splits the new open notes by importance and counts them per account, and counts the notes of every state per day', () => {
      const service = open();
      const openNotes = [
        dashboardNote('a', '2026-11-28T11:00:00Z', { importance: 5, sourceAccountId: 'x' }),
        dashboardNote('b', '2026-11-28T10:00:00Z', { importance: 3, sourceAccountId: 'x' }),
        dashboardNote('c', '2026-11-27T13:00:00Z', { importance: 1, sourceAccountId: 'y' }),
        dashboardNote('old', '2026-11-20T10:00:00Z', { importance: 5, sourceAccountId: 'y' }),
      ];
      const done = dashboardNote('done', '2026-11-28T09:00:00Z', { importance: 5, sourceAccountId: 'x', state: 'Done', stateReason: 'DoneByYou' });
      answerTiles(http, { newest: pagedOf(openNotes), written: pagedOf([...openNotes.slice(0, 3), done, openNotes[3]]) });
      http.expectOne(STATUS_URL).flush(dashboardStatus());

      expect(service.importance()).toEqual({ high: 1, mid: 1, low: 1 });
      expect(service.newPerAccount().get('x')).toBe(2);
      expect(service.newPerAccount().get('y')).toBe(1);
      expect(service.newSummary()?.count).toBe(3);
      expect(service.dailyCounts()?.length).toBe(14);
      expect(service.dailyCounts()?.reduce((sum, day) => sum + (day.count ?? 0), 0)).toBe(5);
    });

    it('keeps the chart apart from the tiles: a failed read of every state leaves the new notes and a failed read of the open notes leaves the chart', () => {
      const service = open();
      newestRequest(http).flush(pagedOf([dashboardNote('a', '2026-11-28T11:00:00Z')]));
      writtenRequest(http).flush(null, { status: 500, statusText: 'Server Error' });
      deadlineRequest(http).flush(pagedOf([]));
      http.expectOne(ACCOUNTS_URL).flush([]);
      http.expectOne((request) => request.url === BULK_URL).flush(pagedOf([]));
      http.expectOne((request) => request.url === FAILED_URL).flush(pagedOf([]));
      http.expectOne(SETTINGS_URL).flush({ noteLanguage: 'de', dailyTokenBudget: 0, tokensUsedToday: 0 });
      http.expectOne(STATUS_URL).flush(dashboardStatus());

      expect(service.writtenNotes.errorKey()).toBe('errors.generic');
      expect(service.dailyCounts()).toBeNull();
      expect(service.newSummary()?.count).toBe(1);

      service.loadNoteCounts();
      newestRequest(http).flush(null, { status: 500, statusText: 'Server Error' });
      writtenRequest(http).flush(pagedOf([dashboardNote('a', '2026-11-28T11:00:00Z')]));
      deadlineRequest(http).flush(pagedOf([]));

      expect(service.newestNotes.errorKey()).toBe('errors.generic');
      expect(service.writtenNotes.errorKey()).toBeNull();
      expect(service.dailyCounts()?.reduce((sum, day) => sum + (day.count ?? 0), 0)).toBe(1);
    });

    it('has no counts before the answer', () => {
      const service = open();

      expect(service.importance()).toBeNull();
      expect(service.dailyCounts()).toBeNull();
      expect(service.newPerAccount().size).toBe(0);
      answerTiles(http);
      http.expectOne(STATUS_URL).flush(dashboardStatus());
    });
  });

  describe('read now', () => {
    const opened = (): DashboardPageService => {
      const service = open();
      answerTiles(http);
      http.expectOne(STATUS_URL).flush(dashboardStatus());
      return service;
    };

    it('starts a pass and then reads the status at once', () => {
      const service = opened();

      service.runNow();
      expect(service.starting()).toBe(true);
      http.expectOne({ method: 'POST', url: START_URL }).flush(null, { status: 202, statusText: 'Accepted' });
      http.expectOne(STATUS_URL).flush(dashboardStatus({ running: true }));

      expect(service.starting()).toBe(false);
      expect(service.runErrorKey()).toBeNull();
      expect(service.status()?.running).toBe(true);
    });

    it('sends no second start while one is open or a pass runs', () => {
      const service = opened();

      service.runNow();
      service.runNow();
      http.expectOne({ method: 'POST', url: START_URL }).flush(null, { status: 202, statusText: 'Accepted' });
      http.expectOne(STATUS_URL).flush(dashboardStatus({ running: true }));

      service.runNow();
      http.expectNone(START_URL);
    });

    it('takes a 409 (a pass already runs) as no error and reads the status', () => {
      const service = opened();

      service.runNow();
      http.expectOne(START_URL).flush(null, { status: 409, statusText: 'Conflict' });
      http.expectOne(STATUS_URL).flush(dashboardStatus({ running: true }));

      expect(service.runErrorKey()).toBeNull();
    });

    it('keeps the error of a failed start for the run tile', () => {
      const service = opened();

      service.runNow();
      http.expectOne(START_URL).flush(null, { status: 500, statusText: 'Server Error' });

      expect(service.runErrorKey()).toBe('errors.generic');
      expect(service.starting()).toBe(false);
    });
  });
});
