// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { MicrosoftSignInCompletion } from '../../domain/models/microsoft/microsoft-sign-in-completion.interface';
import { MicrosoftSignInStart } from '../../domain/models/microsoft/microsoft-sign-in-start.interface';
import { ManualWait } from '../../testing/manual-wait.testing';
import { CLOCK } from '../polling/clock.token';
import { WAIT } from '../polling/wait.token';
import { DeviceCodeSignInService } from './device-code-sign-in.service';

const START_URL = '/api/microsoft-sign-ins';
const COMPLETE_URL = '/api/microsoft-sign-ins/sign-in-1/complete';
const RENEW_URL = '/api/microsoft-sign-ins/accounts/account-9';
const STARTED: MicrosoftSignInStart = {
  signInId: 'sign-in-1',
  userCode: 'ABCD-EFGH',
  verificationUri: 'https://microsoft.com/devicelogin',
  expiresUtc: '2026-11-26T10:15:00Z',
  intervalSeconds: 5,
};
const START_TIME_MS = Date.parse('2026-11-26T10:00:00Z');
const EXPIRY_MS = Date.parse('2026-11-26T10:15:00Z');
const INTERVAL_MS = 5000;
const FIVE_MINUTES_MS = 5 * 60 * 1000;
const CREATED: MicrosoftSignInCompletion = { accountId: 'account-1', renewed: false, mailboxVerified: true };
const NEW_REQUEST = { displayName: 'Privat', mailboxAddress: 'privat@outlook.com' };

describe('DeviceCodeSignInService', () => {
  let http: HttpTestingController;
  let wait: ManualWait;
  let now: number;
  let service: DeviceCodeSignInService;

  beforeEach(() => {
    wait = new ManualWait();
    now = START_TIME_MS;
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        DeviceCodeSignInService,
        { provide: WAIT, useValue: wait.wait },
        { provide: CLOCK, useValue: () => now },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    service = TestBed.inject(DeviceCodeSignInService);
  });

  afterEach(() => http.verify());

  function startNew(started: MicrosoftSignInStart = STARTED): void {
    service.startNew(NEW_REQUEST);
    http.expectOne({ method: 'POST', url: START_URL }).flush(started);
  }

  function answer(status: number, body: MicrosoftSignInCompletion | null = null): void {
    wait.elapse();
    http.expectOne({ method: 'POST', url: COMPLETE_URL }).flush(body, { status, statusText: 'answer' });
  }

  function fail(status: number): void {
    wait.elapse();
    const request = http.expectOne({ method: 'POST', url: COMPLETE_URL });
    if (status === 0) {
      request.error(new ProgressEvent('error'));
    } else {
      request.flush(null, { status, statusText: 'failure' });
    }
  }

  describe('the start', () => {
    it('sends name and address, says that it is starting and that a request is open', () => {
      service.startNew(NEW_REQUEST);

      const request = http.expectOne({ method: 'POST', url: START_URL });
      expect(request.request.body).toEqual(NEW_REQUEST);
      expect(service.phase()).toBe('starting');
      expect(service.requestOpen()).toBe(true);
      request.flush(STARTED);
      expect(service.requestOpen()).toBe(false);
    });

    it('shows the code and waits one interval before the first question', () => {
      startNew();

      expect(service.phase()).toBe('waiting');
      expect(service.started()).toEqual(STARTED);
      expect(wait.requested).toEqual([INTERVAL_MS]);
      http.expectNone(COMPLETE_URL);
    });

    it('renews with POST /api/microsoft-sign-ins/accounts/{id}', () => {
      service.startRenew('account-9');
      http.expectOne({ method: 'POST', url: RENEW_URL }).flush(STARTED);

      expect(service.phase()).toBe('waiting');
    });

    it.each([
      [400, 'device-code.error.invalid'],
      [409, 'device-code.error.not-configured'],
      [412, 'device-code.error.app-rejected'],
      [422, 'device-code.error.exists'],
      [429, 'device-code.error.too-many'],
      [502, 'device-code.error.microsoft-unavailable'],
      [404, 'errors.generic'],
      [500, 'errors.generic'],
      [0, 'errors.unreachable'],
    ])('maps the start answer %i of a new mailbox to %s and asks nothing', (status, key) => {
      service.startNew(NEW_REQUEST);
      const request = http.expectOne(START_URL);
      if (status === 0) {
        request.error(new ProgressEvent('error'));
      } else {
        request.flush(null, { status, statusText: 'failure' });
      }

      expect(service.phase()).toBe('failed');
      expect(service.messageKey()).toBe(key);
      expect(wait.requested).toEqual([]);
      expect(service.requestOpen()).toBe(false);
    });

    it.each([
      [400, 'device-code.error.not-microsoft'],
      [404, 'device-code.error.account-gone'],
      [409, 'device-code.error.not-configured'],
      [412, 'device-code.error.app-rejected'],
      [429, 'device-code.error.too-many'],
      [502, 'device-code.error.microsoft-unavailable'],
    ])('maps the renew answer %i to %s', (status, key) => {
      service.startRenew('account-9');
      http.expectOne(RENEW_URL).flush(null, { status, statusText: 'failure' });

      expect(service.phase()).toBe('failed');
      expect(service.messageKey()).toBe(key);
    });

    it('ends without a text of its own when the session ended during the start (401)', () => {
      service.startNew(NEW_REQUEST);
      http.expectOne(START_URL).flush(null, { status: 401, statusText: 'Unauthorized' });

      expect(service.phase()).toBe('failed');
      expect(service.messageKey()).toBeNull();
      expect(service.requestOpen()).toBe(false);
    });
  });

  describe('the questions', () => {
    it('asks strictly one question at a time: no wait runs while a question is open', () => {
      startNew();
      wait.elapse();

      expect(http.match({ method: 'POST', url: COMPLETE_URL }).length).toBe(1);
      expect(service.requestOpen()).toBe(true);
      expect(wait.pendingCount).toBe(0);
      expect(wait.requested).toEqual([INTERVAL_MS]);
    });

    it('asks again after 202, and only after the previous answer', () => {
      startNew();
      answer(202);

      expect(service.phase()).toBe('waiting');
      expect(service.requestOpen()).toBe(false);
      expect(wait.requested).toEqual([INTERVAL_MS, INTERVAL_MS]);
      http.expectNone(COMPLETE_URL);
    });

    it('never waits less than one second, even if the API says 0', () => {
      startNew({ ...STARTED, intervalSeconds: 0 });

      expect(wait.requested).toEqual([1000]);
    });

    it('waits the usual five seconds when the API sends no usable interval', () => {
      startNew({ ...STARTED, intervalSeconds: null as unknown as number });

      expect(wait.requested).toEqual([INTERVAL_MS]);
    });

    it('waits longer when the API asks for it', () => {
      startNew({ ...STARTED, intervalSeconds: 12 });

      expect(wait.requested).toEqual([12000]);
    });

    it('ends with the new account and says that the mailbox was checked', () => {
      startNew();
      answer(201, CREATED);

      expect(service.phase()).toBe('done');
      expect(service.completion()).toEqual(CREATED);
      expect(service.messageKey()).toBe('device-code.status.done');
      expect(service.requestOpen()).toBe(false);
      expect(wait.pendingCount).toBe(0);
    });

    it('says so when the sign-in was saved but the mailbox could not be checked', () => {
      startNew();
      answer(200, { accountId: 'account-1', renewed: true, mailboxVerified: false });

      expect(service.phase()).toBe('done');
      expect(service.messageKey()).toBe('device-code.status.done-unverified');
    });

    it.each([
      [404, 'device-code.error.ended'],
      [409, 'device-code.error.declined'],
      [410, 'device-code.error.expired'],
      [412, 'device-code.error.app-rejected'],
      [422, 'device-code.error.exists'],
      [424, 'device-code.error.mailbox-refused'],
      [502, 'device-code.error.microsoft-failed'],
      [400, 'errors.generic'],
    ])('ends on a final answer %i of complete with %s and asks no more', (status, key) => {
      startNew();
      fail(status);

      expect(service.phase()).toBe('failed');
      expect(service.messageKey()).toBe(key);
      expect(wait.pendingCount).toBe(0);
    });

    it('stops without a text of its own when the session ended (401)', () => {
      startNew();
      fail(401);

      expect(service.phase()).toBe('failed');
      expect(service.messageKey()).toBeNull();
      expect(wait.pendingCount).toBe(0);
    });
  });

  describe('failures on the way', () => {
    it('keeps asking after a transient failure but never claims to be waiting after three in a row', () => {
      startNew();
      fail(0);
      expect(service.failures()).toBe(1);
      expect(service.phase()).toBe('waiting');
      fail(503);
      expect(service.failures()).toBe(2);
      fail(0);

      expect(service.phase()).toBe('connection-problem');
      expect(service.messageKey()).toBe('device-code.status.connection-lost');
      expect(service.started()).toEqual(STARTED);
      expect(wait.pendingCount).toBe(0);
    });

    it('says that Distill reported an error, not that it is unreachable, after three server errors in a row', () => {
      startNew();
      fail(500);
      fail(500);
      fail(500);

      expect(service.phase()).toBe('connection-problem');
      expect(service.messageKey()).toBe('device-code.status.server-error');
      expect(wait.pendingCount).toBe(0);
    });

    it('names the last failure of the three: unreachable when the last one was', () => {
      startNew();
      fail(500);
      fail(503);
      fail(0);

      expect(service.messageKey()).toBe('device-code.status.connection-lost');
    });

    it('asks again when the user retries after a connection problem', () => {
      startNew();
      fail(0);
      fail(0);
      fail(0);

      service.retryAfterConnectionProblem();

      expect(service.phase()).toBe('waiting');
      expect(service.failures()).toBe(0);
      expect(service.messageKey()).toBeNull();
      answer(201, CREATED);
      expect(service.phase()).toBe('done');
    });

    it('does not ask again from a retry once the code has run out', () => {
      startNew();
      fail(0);
      fail(0);
      fail(0);
      now = EXPIRY_MS + INTERVAL_MS;

      service.retryAfterConnectionProblem();

      expect(service.phase()).toBe('failed');
      expect(service.messageKey()).toBe('device-code.error.expired');
      expect(wait.pendingCount).toBe(0);
    });

    it('forgets earlier failures after a real answer', () => {
      startNew();
      fail(0);
      answer(202);

      expect(service.failures()).toBe(0);
    });
  });

  describe('the expiry time', () => {
    it('stops at the expiry time instead of asking forever', () => {
      startNew();
      now = EXPIRY_MS + INTERVAL_MS;
      answer(202);

      expect(service.phase()).toBe('failed');
      expect(service.messageKey()).toBe('device-code.error.expired');
      expect(wait.pendingCount).toBe(0);
    });

    it('also stops at the expiry time after a transient failure', () => {
      startNew();
      now = EXPIRY_MS + INTERVAL_MS;
      fail(0);

      expect(service.phase()).toBe('failed');
      expect(service.messageKey()).toBe('device-code.error.expired');
    });

    it('reads an expiry time without an offset as UTC: five minutes in, it still waits', () => {
      startNew({ ...STARTED, expiresUtc: '2026-11-26T10:15:00' });
      now = START_TIME_MS + FIVE_MINUTES_MS;
      answer(202);

      expect(service.phase()).toBe('waiting');
    });

    it('reads an expiry time without an offset as UTC: after it, it stops', () => {
      startNew({ ...STARTED, expiresUtc: '2026-11-26T10:15:00' });
      now = EXPIRY_MS + INTERVAL_MS + 1000;
      answer(202);

      expect(service.phase()).toBe('failed');
      expect(service.messageKey()).toBe('device-code.error.expired');
    });
  });

  describe('ending', () => {
    it('drops the open question of an earlier sign-in when a new one starts', () => {
      startNew();
      wait.elapse();
      const old = http.expectOne(COMPLETE_URL);

      service.startRenew('account-9');
      http.expectOne({ method: 'POST', url: RENEW_URL }).flush({ ...STARTED, signInId: 'sign-in-2' });

      expect(old.cancelled).toBe(true);
      expect(service.started()?.signInId).toBe('sign-in-2');
      expect(service.phase()).toBe('waiting');
    });

    it('drops an answer of an earlier sign-in that still arrives after a new one started', () => {
      startNew();
      wait.elapse();
      const old = http.expectOne(COMPLETE_URL);
      service.startRenew('account-9');
      http.expectOne({ method: 'POST', url: RENEW_URL }).flush({ ...STARTED, signInId: 'sign-in-2' });

      if (!old.cancelled) old.flush(CREATED, { status: 201, statusText: 'Created' });

      expect(service.started()?.signInId).toBe('sign-in-2');
      expect(service.phase()).toBe('waiting');
      expect(service.completion()).toBeNull();
      expect(wait.pendingCount).toBe(1);
    });

    it('drops an answer that still arrives after stop()', () => {
      startNew();
      wait.elapse();
      const open = http.expectOne(COMPLETE_URL);
      service.stop();

      if (!open.cancelled) open.flush(CREATED, { status: 201, statusText: 'Created' });

      expect(service.phase()).toBe('waiting');
      expect(service.completion()).toBeNull();
    });

    it('stops asking when stopped, and no request is open any more', () => {
      startNew();
      wait.elapse();
      const open = http.expectOne(COMPLETE_URL);

      service.stop();

      expect(open.cancelled).toBe(true);
      expect(wait.pendingCount).toBe(0);
      expect(service.requestOpen()).toBe(false);
    });

    it('stops when its injector is destroyed', () => {
      startNew();

      TestBed.resetTestingModule();

      expect(wait.pendingCount).toBe(0);
    });
  });

  describe('limits against a wrong or hostile answer of the start', () => {
    const MAX_INTERVAL_MS = 60000;
    const THIRTY_MINUTES_MS = 30 * 60 * 1000;
    const ONE_YEAR_MS = 365 * 24 * 60 * 60 * 1000;
    const iso = (milliseconds: number): string => new Date(milliseconds).toISOString();

    it('waits at most 60 seconds, however large the interval is', () => {
      startNew({ ...STARTED, intervalSeconds: 3000000 });

      expect(wait.requested).toEqual([MAX_INTERVAL_MS]);
    });

    it('waits exactly 60 seconds when the API asks for 60', () => {
      startNew({ ...STARTED, intervalSeconds: 60 });

      expect(wait.requested).toEqual([MAX_INTERVAL_MS]);
    });

    it.each([
      ['Infinity', Infinity, INTERVAL_MS],
      ['-Infinity', -Infinity, INTERVAL_MS],
      ['NaN', Number.NaN, INTERVAL_MS],
      ['a text', 'soon' as unknown as number, INTERVAL_MS],
      ['a negative number', -7, 1000],
      ['a huge number (1e300)', 1e300, MAX_INTERVAL_MS],
    ])('turns the interval %s into a usable wait, never into a timer that fires at once', (_label, interval, expectedMs) => {
      startNew({ ...STARTED, intervalSeconds: interval });

      expect(wait.requested).toEqual([expectedMs]);
    });

    it.each([
      ['missing', undefined as unknown as string],
      ['null', null as unknown as string],
      ['empty', ''],
      ['garbage', 'tomorrow, around noon'],
      ['already past', iso(START_TIME_MS - 1000)],
      ['exactly now', iso(START_TIME_MS)],
      ['more than 30 minutes ahead', iso(START_TIME_MS + THIRTY_MINUTES_MS + 1000)],
      ['a year ahead', iso(START_TIME_MS + ONE_YEAR_MS)],
    ])('says that the sign-in could not be started correctly when the expiry time is %s, shows no code and asks nothing', (_label, expiresUtc) => {
      startNew({ ...STARTED, expiresUtc });

      expect(service.phase()).toBe('failed');
      expect(service.messageKey()).toBe('device-code.error.start-invalid');
      expect(service.started()).toBeNull();
      expect(service.requestOpen()).toBe(false);
      expect(wait.requested).toEqual([]);
      http.expectNone(COMPLETE_URL);
    });

    it('accepts an expiry time exactly 30 minutes ahead and one second ahead', () => {
      startNew({ ...STARTED, expiresUtc: iso(START_TIME_MS + THIRTY_MINUTES_MS) });
      expect(service.phase()).toBe('waiting');
      service.stop();
      startNew({ ...STARTED, expiresUtc: iso(START_TIME_MS + 1000) });
      expect(service.phase()).toBe('waiting');
    });

    it('checks the expiry time of a renewal in the same way', () => {
      service.startRenew('account-9');
      http.expectOne(RENEW_URL).flush({ ...STARTED, expiresUtc: 'garbage' });

      expect(service.phase()).toBe('failed');
      expect(service.messageKey()).toBe('device-code.error.start-invalid');
      expect(service.started()).toBeNull();
    });

    it('stops after 30 minutes of waiting although the clock never moves and the expiry time never comes', () => {
      startNew({ ...STARTED, expiresUtc: iso(START_TIME_MS + THIRTY_MINUTES_MS), intervalSeconds: 60 });

      for (let questions = 0; questions < 30 && service.phase() === 'waiting'; questions += 1) {
        answer(202);
      }

      expect(service.phase()).toBe('failed');
      expect(service.messageKey()).toBe('device-code.error.expired');
      expect(wait.requested.length).toBe(30);
      expect(wait.pendingCount).toBe(0);
    });

    it('does not start counting again when the owner retries after a connection problem', () => {
      startNew({ ...STARTED, expiresUtc: iso(START_TIME_MS + THIRTY_MINUTES_MS), intervalSeconds: 60 });
      for (let round = 0; round < 27; round += 1) {
        answer(202);
      }
      fail(0);
      fail(0);
      fail(0);
      expect(service.phase()).toBe('connection-problem');

      service.retryAfterConnectionProblem();

      expect(service.phase()).toBe('failed');
      expect(service.messageKey()).toBe('device-code.error.expired');
    });
  });

  describe('the open-link setup', () => {
    const OPEN_LINKS_URL = '/api/microsoft-sign-ins/accounts/account-9/open-links';
    const ENABLED: MicrosoftSignInCompletion = { accountId: 'account-9', renewed: true, mailboxVerified: true, openLinksEnabled: true };

    it('starts with POST …/accounts/{id}/open-links and ends with its own done text', () => {
      service.startOpenLinks('account-9');
      http.expectOne({ method: 'POST', url: OPEN_LINKS_URL }).flush(STARTED);
      expect(service.phase()).toBe('waiting');

      answer(200, ENABLED);

      expect(service.phase()).toBe('done');
      expect(service.messageKey()).toBe('device-code.status.open-links-done');
      expect(service.completion()).toEqual(ENABLED);
    });

    it('keeps the mailbox done text for a mailbox sign-in', () => {
      startNew();

      answer(201, CREATED);

      expect(service.messageKey()).toBe('device-code.status.done');
    });

    it('says that the new sign-in could not be proven on 422 and offers to start again', () => {
      service.startOpenLinks('account-9');
      http.expectOne({ method: 'POST', url: OPEN_LINKS_URL }).flush(STARTED);

      fail(422);

      expect(service.phase()).toBe('failed');
      expect(service.messageKey()).toBe('device-code.error.open-links-not-verified');
    });

    it('says that the mailbox needs a new sign-in first on 424 at the start', () => {
      service.startOpenLinks('account-9');
      http.expectOne({ method: 'POST', url: OPEN_LINKS_URL }).flush(null, { status: 424, statusText: 'failure' });

      expect(service.phase()).toBe('failed');
      expect(service.messageKey()).toBe('device-code.error.mailbox-needs-sign-in');
    });

    it('says that another Microsoft account was signed in on 424 at the end', () => {
      service.startOpenLinks('account-9');
      http.expectOne({ method: 'POST', url: OPEN_LINKS_URL }).flush(STARTED);

      fail(424);

      expect(service.messageKey()).toBe('device-code.error.mailbox-refused');
    });

    it('keeps the "address exists" text for 422 of a new mailbox', () => {
      startNew();

      fail(422);

      expect(service.messageKey()).toBe('device-code.error.exists');
    });

    it('forgets the open-link texts when the next sign-in is a renewal', () => {
      service.startOpenLinks('account-9');
      http.expectOne({ method: 'POST', url: OPEN_LINKS_URL }).flush(STARTED);
      service.startRenew('account-9');
      http.expectOne({ method: 'POST', url: RENEW_URL }).flush(STARTED);

      fail(422);

      expect(service.messageKey()).toBe('device-code.error.exists');
    });
  });
});
