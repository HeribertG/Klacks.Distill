// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { createEnvironmentInjector, EnvironmentInjector } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { PipelineLastPass } from '../../domain/models/pipeline/pipeline-last-pass.interface';
import { PipelineStatus } from '../../domain/models/pipeline/pipeline-status.interface';
import { ManualWait } from '../../testing/manual-wait.testing';
import { CLOCK } from '../polling/clock.token';
import { WAIT } from '../polling/wait.token';
import { RunPageService } from './run-page.service';

const STATUS_URL = '/api/pipeline/status';
const START_URL = '/api/pipeline/start';
const ACCOUNTS_URL = '/api/source-accounts';
const POLL_INTERVAL_MS = 3000;
const START_SENT_AT = Date.parse('2026-11-26T10:00:00Z');
const AFTER_START_SENT = '2026-11-26T10:00:00.250Z';
const BEFORE_START_SENT = '2026-11-26T09:58:00Z';
const IDLE: PipelineStatus = { running: false, runningSinceUtc: null, lastPass: null, pollingEnabled: true, pollIntervalMinutes: 5 };
const RUNNING: PipelineStatus = { ...IDLE, running: true, runningSinceUtc: '2026-11-26T10:00:00Z' };

const passStartedAt = (startedUtc: string): PipelineLastPass => ({
  startedUtc,
  finishedUtc: '2026-11-26T10:01:00Z',
  outcome: 'Completed',
  counters: null,
});

describe('RunPageService', () => {
  let http: HttpTestingController;
  let wait: ManualWait;
  let service: RunPageService;
  let now: number;

  beforeEach(() => {
    wait = new ManualWait();
    now = START_SENT_AT;
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        RunPageService,
        { provide: WAIT, useValue: wait.wait },
        { provide: CLOCK, useValue: () => now },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    service = TestBed.inject(RunPageService);
  });

  afterEach(() => http.verify({ ignoreCancelled: true }));

  function load(status: PipelineStatus): void {
    service.load();
    http.expectOne(ACCOUNTS_URL).flush([]);
    http.expectOne(STATUS_URL).flush(status);
  }

  function failStatus(status: number): void {
    const request = http.expectOne(STATUS_URL);
    if (status === 0) {
      request.error(new ProgressEvent('error'));
    } else {
      request.flush(null, { status, statusText: 'failure' });
    }
  }

  function startAccepted(): void {
    service.start();
    now += 50;
    http.expectOne({ method: 'POST', url: START_URL }).flush(null, { status: 202, statusText: 'Accepted' });
  }

  describe('reading the status', () => {
    it('asks first and says "checking", not "idle", until the first answer is in', () => {
      service.load();

      expect(service.phase()).toBe('checking');
      expect(service.status()).toBeNull();
      http.expectOne(ACCOUNTS_URL).flush([]);
      http.expectOne(STATUS_URL).flush(IDLE);
      expect(service.phase()).toBe('idle');
    });

    it('reads the status once and does not poll while no pass runs', () => {
      load(IDLE);

      expect(service.status()).toEqual(IDLE);
      expect(service.running()).toBe(false);
      expect(wait.pendingCount).toBe(0);
    });

    it('polls every three seconds while a pass runs, stops when it ended and then reads the mailboxes again', () => {
      load(RUNNING);
      expect(wait.requested).toEqual([POLL_INTERVAL_MS]);
      expect(service.phase()).toBe('running');

      wait.elapse();
      http.expectOne(STATUS_URL).flush(RUNNING);
      wait.elapse();
      http.expectOne(STATUS_URL).flush(IDLE);

      expect(service.running()).toBe(false);
      expect(wait.pendingCount).toBe(0);
      http.expectOne(ACCOUNTS_URL).flush([]);
    });

    it('follows a pass that runs although nobody here started it, also when the start time is not known yet', () => {
      load({ ...RUNNING, runningSinceUtc: null });

      expect(service.running()).toBe(true);
      expect(wait.pendingCount).toBe(1);
    });

    it('lets a manual refresh replace the waiting poll and drops a slower older answer', () => {
      load(RUNNING);

      service.refresh();
      expect(wait.pendingCount).toBe(0);
      const first = http.expectOne(STATUS_URL);
      service.refresh();
      const second = http.expectOne(STATUS_URL);

      expect(first.cancelled).toBe(true);
      second.flush(IDLE);
      expect(service.running()).toBe(false);
      http.expectOne(ACCOUNTS_URL).flush([]);
    });
  });

  describe('failures', () => {
    it('never claims "running" after three failed status reads in a row', () => {
      load(RUNNING);
      wait.elapse();
      failStatus(0);
      wait.elapse();
      failStatus(503);
      wait.elapse();
      failStatus(0);

      expect(service.statusUnknown()).toBe(true);
      expect(service.phase()).toBe('unknown');
      expect(service.running()).toBe(false);
      expect(wait.pendingCount).toBe(0);
    });

    it('keeps polling after fewer than three failures and forgets them after a success', () => {
      load(RUNNING);
      wait.elapse();
      failStatus(0);
      expect(service.statusUnknown()).toBe(false);
      expect(service.failures()).toBe(1);
      wait.elapse();
      http.expectOne(STATUS_URL).flush(RUNNING);

      expect(service.failures()).toBe(0);
      expect(wait.pendingCount).toBe(1);
    });

    it('counts failures across a success: two, one success, two more are not three in a row', () => {
      load(RUNNING);
      wait.elapse();
      failStatus(0);
      wait.elapse();
      failStatus(0);
      wait.elapse();
      http.expectOne(STATUS_URL).flush(RUNNING);
      wait.elapse();
      failStatus(0);
      wait.elapse();
      failStatus(0);

      expect(service.statusUnknown()).toBe(false);
      expect(wait.pendingCount).toBe(1);
    });

    it('says "checking" and not "idle" while the very first read fails, and "unknown" after the third failure', () => {
      service.load();
      http.expectOne(ACCOUNTS_URL).flush([]);
      failStatus(0);

      expect(service.phase()).toBe('checking');
      expect(wait.pendingCount).toBe(1);
      wait.elapse();
      failStatus(0);
      expect(service.phase()).toBe('checking');
      wait.elapse();
      failStatus(500);

      expect(service.phase()).toBe('unknown');
      expect(wait.pendingCount).toBe(0);
    });

    it('turns "unknown" at once, without waiting for a retry, when a manual read fails while nothing was running', () => {
      load(IDLE);

      service.refresh();
      failStatus(0);

      expect(service.phase()).toBe('unknown');
      expect(wait.pendingCount).toBe(0);
    });

    it('recovers from "unknown" with a manual retry', () => {
      load(RUNNING);
      wait.elapse();
      failStatus(0);
      wait.elapse();
      failStatus(0);
      wait.elapse();
      failStatus(0);

      service.refresh();
      http.expectOne(STATUS_URL).flush(RUNNING);

      expect(service.phase()).toBe('running');
      expect(service.failures()).toBe(0);
      expect(wait.pendingCount).toBe(1);
    });

    it('stops on 401 without counting it and without waiting again', () => {
      load(RUNNING);
      wait.elapse();
      failStatus(401);

      expect(wait.pendingCount).toBe(0);
      expect(service.failures()).toBe(0);
      expect(service.statusUnknown()).toBe(false);
    });
  });

  describe('leaving the page', () => {
    it('stops polling when the page is left', () => {
      load(RUNNING);
      expect(wait.pendingCount).toBe(1);

      TestBed.resetTestingModule();

      expect(wait.pendingCount).toBe(0);
    });

    it('cancels a status read that is still open when the page is left', () => {
      load(RUNNING);
      wait.elapse();
      const open = http.expectOne(STATUS_URL);

      TestBed.resetTestingModule();

      expect(open.cancelled).toBe(true);
      expect(wait.pendingCount).toBe(0);
    });
  });

  describe('a start after the page has ended', () => {
    it('does not stay in "starting" forever when the page was already gone when the start was asked for', () => {
      const injector = createEnvironmentInjector([RunPageService], TestBed.inject(EnvironmentInjector));
      const ended = injector.get(RunPageService);
      ended.load();
      http.expectOne(ACCOUNTS_URL).flush([]);
      http.expectOne(STATUS_URL).flush(IDLE);
      injector.destroy();

      ended.start();

      expect(ended.starting()).toBe(false);
      http.expectNone({ method: 'POST', url: START_URL });
    });
  });

  describe('starting a pass', () => {
    it('starts a pass, follows it and shows its result when the last pass began after the start was sent', () => {
      load(IDLE);

      startAccepted();
      http.expectOne(STATUS_URL).flush(RUNNING);
      expect(service.phase()).toBe('running');
      expect(service.errorKey()).toBeNull();
      expect(service.passResult()).toBe('none');
      expect(wait.pendingCount).toBe(1);

      wait.elapse();
      http.expectOne(STATUS_URL).flush({ ...IDLE, lastPass: passStartedAt(AFTER_START_SENT) });

      expect(service.passResult()).toBe('result');
      http.expectOne(ACCOUNTS_URL).flush([]);
    });

    it('takes the time of the start from before the request was sent, so a fast pass is not lost', () => {
      load(IDLE);
      now = START_SENT_AT;
      service.start();
      now = START_SENT_AT + 5000;
      http.expectOne(START_URL).flush(null, { status: 202, statusText: 'Accepted' });

      http.expectOne(STATUS_URL).flush({ ...IDLE, lastPass: passStartedAt(AFTER_START_SENT) });

      expect(service.passResult()).toBe('result');
      http.expectOne(ACCOUNTS_URL).flush([]);
    });

    it('reads the mailboxes again when the pass is already over at the first read after the start', () => {
      load(IDLE);

      startAccepted();
      http.expectOne(STATUS_URL).flush({ ...IDLE, lastPass: passStartedAt(AFTER_START_SENT) });

      expect(service.phase()).toBe('idle');
      expect(wait.pendingCount).toBe(0);
      http.expectOne(ACCOUNTS_URL).flush([]);
    });

    it('has no result for this pass when the last pass is older than the start', () => {
      load({ ...IDLE, lastPass: passStartedAt(BEFORE_START_SENT) });

      startAccepted();
      http.expectOne(STATUS_URL).flush({ ...IDLE, lastPass: passStartedAt(BEFORE_START_SENT) });

      expect(service.passResult()).toBe('no-result');
      http.expectOne(ACCOUNTS_URL).flush([]);
    });

    it('has no result for this pass when there is no last pass at all', () => {
      load(IDLE);

      startAccepted();
      http.expectOne(STATUS_URL).flush(IDLE);

      expect(service.passResult()).toBe('no-result');
      http.expectOne(ACCOUNTS_URL).flush([]);
    });

    it('gives no verdict on the pass while the status is unknown', () => {
      load(IDLE);
      startAccepted();
      failStatus(0);
      wait.elapse();
      failStatus(0);
      wait.elapse();
      failStatus(0);

      expect(service.phase()).toBe('unknown');
      expect(service.passResult()).toBe('none');
    });

    it('gives no verdict for a pass that this page did not start', () => {
      load({ ...IDLE, lastPass: passStartedAt(AFTER_START_SENT) });

      expect(service.passResult()).toBe('none');
    });

    it('keeps the start button off from the click until the first status after the start is in', () => {
      load(IDLE);
      expect(service.startDisabled()).toBe(false);

      service.start();
      expect(service.startDisabled()).toBe(true);
      http.expectOne(START_URL).flush(null, { status: 202, statusText: 'Accepted' });
      expect(service.starting()).toBe(false);
      expect(service.startDisabled()).toBe(true);

      http.expectOne(STATUS_URL).flush(RUNNING);
      expect(service.startDisabled()).toBe(true);
      wait.elapse();
      http.expectOne(STATUS_URL).flush({ ...IDLE, lastPass: passStartedAt(AFTER_START_SENT) });
      expect(service.startDisabled()).toBe(false);
      http.expectOne(ACCOUNTS_URL).flush([]);
    });

    it('sends no second start while one is in flight, accepted or running', () => {
      load(IDLE);

      service.start();
      service.start();
      http.expectOne(START_URL).flush(null, { status: 202, statusText: 'Accepted' });
      service.start();
      http.expectOne(STATUS_URL).flush(RUNNING);
      service.start();

      http.expectNone(START_URL);
    });

    it('does not start before the first status is known', () => {
      service.load();
      http.expectOne(ACCOUNTS_URL).flush([]);

      service.start();

      http.expectNone(START_URL);
      http.expectOne(STATUS_URL).flush(IDLE);
    });

    it('says a pass is already running on 409, is no error, sets no start time and follows that pass', () => {
      load(IDLE);

      service.start();
      http.expectOne(START_URL).flush({ title: 'Conflict' }, { status: 409, statusText: 'Conflict' });
      http.expectOne(STATUS_URL).flush(RUNNING);

      expect(service.errorKey()).toBeNull();
      expect(service.noticeKey()).toBe('run.notice.running');
      expect(service.running()).toBe(true);
      expect(wait.pendingCount).toBe(1);

      wait.elapse();
      http.expectOne(STATUS_URL).flush({ ...IDLE, lastPass: passStartedAt(AFTER_START_SENT) });
      expect(service.passResult()).toBe('none');
      expect(service.noticeKey()).toBeNull();
      http.expectOne(ACCOUNTS_URL).flush([]);
    });

    it('shows a real error for a failed start and allows another try', () => {
      load(IDLE);

      service.start();
      http.expectOne(START_URL).flush(null, { status: 500, statusText: 'Server Error' });

      expect(service.errorKey()).toBe('errors.generic');
      expect(service.startDisabled()).toBe(false);
      expect(service.passResult()).toBe('none');
      expect(wait.pendingCount).toBe(0);
    });

    it('says "not reachable" when the start cannot be sent', () => {
      load(IDLE);

      service.start();
      http.expectOne(START_URL).error(new ProgressEvent('error'));

      expect(service.errorKey()).toBe('errors.unreachable');
    });

    it('sets no error of its own on 401, the sign-in page takes over', () => {
      load(IDLE);

      service.start();
      http.expectOne(START_URL).flush(null, { status: 401, statusText: 'Unauthorized' });

      expect(service.errorKey()).toBeNull();
      expect(service.startDisabled()).toBe(false);
    });

    it('clears an old error when a new start is sent', () => {
      load(IDLE);
      service.start();
      http.expectOne(START_URL).flush(null, { status: 500, statusText: 'Server Error' });

      service.start();

      expect(service.errorKey()).toBeNull();
      http.expectOne(START_URL);
    });
  });

  describe('the mailboxes', () => {
    it('keeps the last list and names the problem when reading it fails', () => {
      service.load();
      http.expectOne(ACCOUNTS_URL).flush([{ id: 'a-1' }]);
      http.expectOne(STATUS_URL).flush(IDLE);

      service.reloadAccounts();
      http.expectOne(ACCOUNTS_URL).flush(null, { status: 500, statusText: 'Server Error' });

      expect(service.accounts.value()).toHaveLength(1);
      expect(service.accounts.errorKey()).toBe('errors.generic');
    });
  });
});
