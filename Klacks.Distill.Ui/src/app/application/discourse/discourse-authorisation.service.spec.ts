// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { createEnvironmentInjector, EnvironmentInjector } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { DiscourseAuthorisationStarted } from '../../domain/models/discourse/discourse-authorisation-started.interface';
import { StartDiscourseAuthorisationRequest } from '../../domain/models/discourse/start-discourse-authorisation-request.interface';
import { ManualWait } from '../../testing/manual-wait.testing';
import { MailboxesPageService } from '../mailboxes/mailboxes-page.service';
import { CLOCK } from '../polling/clock.token';
import { WAIT } from '../polling/wait.token';
import { DiscourseAuthorisationService } from './discourse-authorisation.service';

type FlushBody = Parameters<TestRequest['flush']>[0];

const START_URL = '/api/discourse-accounts/authorisations';
const RENEW_URL = '/api/discourse-accounts/acc-9/authorisations';
const POLL_URL = '/api/discourse-accounts/authorisations/a-1/poll';
const CANCEL_URL = '/api/discourse-accounts/authorisations/a-1';
const NOW_MS = Date.parse('2026-12-02T10:00:00Z');
const STARTED: DiscourseAuthorisationStarted = {
  authorisationId: 'a-1',
  userCode: 'ABCD-EFGH',
  activationUrl: 'https://forum.example/user-api-key/activate',
  expiresInSeconds: 600,
  pollIntervalSeconds: 5,
};
const REQUEST: StartDiscourseAuthorisationRequest = { forum: 'forum.example', processingMode: 'Distill', notifyPreviewEnabled: true };
const CREATED = { state: 'created', accountId: 'acc-1', forum: 'forum.example', userName: 'anna' };
const RENEWED = { state: 'renewed', accountId: 'acc-9' };

describe('DiscourseAuthorisationService', () => {
  let http: HttpTestingController;
  let wait: ManualWait;
  let now: number;
  let service: DiscourseAuthorisationService;
  let page: { load: ReturnType<typeof vi.fn> };

  beforeEach(() => {
    wait = new ManualWait();
    now = NOW_MS;
    page = { load: vi.fn() };
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        DiscourseAuthorisationService,
        { provide: MailboxesPageService, useValue: page },
        { provide: WAIT, useValue: wait.wait },
        { provide: CLOCK, useValue: () => now },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    service = TestBed.inject(DiscourseAuthorisationService);
  });

  afterEach(() => http.verify());

  const start = (body: FlushBody = STARTED): void => {
    service.startNew(REQUEST);
    http.expectOne({ method: 'POST', url: START_URL }).flush(body, { status: 201, statusText: 'Created' });
  };
  const second = (): void => {
    now += 1000;
    wait.elapse();
  };
  const seconds = (count: number): void => {
    for (let index = 0; index < count; index += 1) second();
  };
  const pollAfter = (count: number): TestRequest => {
    seconds(count);
    return http.expectOne({ method: 'POST', url: POLL_URL });
  };
  const answer = (request: TestRequest, body: FlushBody): void => request.flush(body);
  const fail = (request: TestRequest, status: number, body: FlushBody = null): void => request.flush(body, { status, statusText: 'failure' });
  const noPollNow = (): void => http.expectNone(POLL_URL);

  describe('the start', () => {
    it('sends the request, says that a request is open, then waits for the confirmation with the countdown at the full time', () => {
      service.startNew(REQUEST);

      const request = http.expectOne({ method: 'POST', url: START_URL });
      expect(request.request.body).toEqual(REQUEST);
      expect(service.phase()).toBe('starting');
      expect(service.requestOpen()).toBe(true);

      request.flush(STARTED, { status: 201, statusText: 'Created' });

      expect(service.phase()).toBe('waiting');
      expect(service.started()).toEqual(STARTED);
      expect(service.requestOpen()).toBe(false);
      expect(service.remainingSeconds()).toBe(600);
      expect(service.refusalKey()).toBeNull();
    });

    it('renews with an empty body on the account of the renewal', () => {
      service.startRenew('acc-9');

      http.expectOne({ method: 'POST', url: RENEW_URL }).flush(STARTED, { status: 201, statusText: 'Created' });

      expect(service.phase()).toBe('waiting');
    });

    it.each([
      [400, 'discourse-add.error.invalid'],
      [409, 'discourse-add.error.too-many'],
      [413, 'discourse-add.error.invalid'],
      [502, 'discourse-add.error.unreachable'],
      [500, 'errors.generic'],
    ])('goes back to the start with the sentence for the refusal %s', (status, key) => {
      service.startNew(REQUEST);

      fail(http.expectOne(START_URL), status);

      expect(service.phase()).toBe('idle');
      expect(service.refusalKey()).toBe(key);
      expect(service.requestOpen()).toBe(false);
      expect(wait.pendingCount).toBe(0);
    });

    it('clears a shown refusal while nothing runs, and not while an attempt waits', () => {
      service.startNew(REQUEST);
      fail(http.expectOne(START_URL), 502);
      expect(service.refusalKey()).not.toBeNull();

      service.clearRefusal();

      expect(service.refusalKey()).toBeNull();
      expect(service.refusalSeconds()).toBeNull();
    });

    it('names the reason of a 424', () => {
      service.startNew(REQUEST);

      fail(http.expectOne(START_URL), 424, { reason: 'noDeviceCode' });

      expect(service.refusalKey()).toBe('discourse-add.error.no-device-code');
    });

    it('keeps the wait of a 429', () => {
      service.startNew(REQUEST);

      http.expectOne(START_URL).flush(null, { status: 429, statusText: 'Too Many Requests', headers: { 'Retry-After': '45' } });

      expect(service.refusalKey()).toBe('discourse-add.error.rate-limited-wait');
      expect(service.refusalSeconds()).toBe(45);
    });

    it('uses the renewal sentences for the 404 and the 409 of a renewal', () => {
      service.startRenew('acc-9');
      fail(http.expectOne(RENEW_URL), 404);
      expect(service.refusalKey()).toBe('mailboxes.error.gone');

      service.startRenew('acc-9');
      fail(http.expectOne(RENEW_URL), 409);
      expect(service.refusalKey()).toBe('discourse-add.error.renew-conflict');
    });

    it('ends without a text on a 401, because the sign-in page takes over, and cancels nothing', () => {
      service.startNew(REQUEST);

      fail(http.expectOne(START_URL), 401);

      expect(service.phase()).toBe('failed');
      expect(service.messageKey()).toBeNull();
      expect(service.refusalKey()).toBeNull();
    });

    it.each([
      ['an empty id', { ...STARTED, authorisationId: '' }],
      ['no time', { ...STARTED, expiresInSeconds: 0 }],
      ['a time of more than half an hour', { ...STARTED, expiresInSeconds: 1801 }],
      ['no code', { ...STARTED, userCode: '' }],
      ['no link', { ...STARTED, activationUrl: '' }],
      ['nothing', null],
    ])('refuses a start answer with %s and asks nothing', (_name, body) => {
      service.startNew(REQUEST);

      http.expectOne(START_URL).flush(body, { status: 201, statusText: 'Created' });
      const cancel = http.match({ method: 'DELETE', url: CANCEL_URL });
      cancel.forEach((request) => request.flush(null, { status: 204, statusText: 'No Content' }));

      expect(service.phase()).toBe('idle');
      expect(service.refusalKey()).toBe('discourse-add.error.start-invalid');
      expect(wait.pendingCount).toBe(0);
    });

    it('cancels an attempt whose answer was unusable but named an id', () => {
      service.startNew(REQUEST);

      http.expectOne(START_URL).flush({ ...STARTED, expiresInSeconds: 0 }, { status: 201, statusText: 'Created' });

      http.expectOne({ method: 'DELETE', url: CANCEL_URL }).flush(null, { status: 204, statusText: 'No Content' });
    });

    it('ignores a second start while the first one runs', () => {
      service.startNew(REQUEST);
      service.startNew(REQUEST);

      http.expectOne(START_URL).flush(STARTED, { status: 201, statusText: 'Created' });
    });
  });

  describe('polling', () => {
    it('does not ask before the interval is over, then asks once, and never two questions at the same time', () => {
      start();

      seconds(4);
      noPollNow();
      const first = pollAfter(1);
      expect(service.requestOpen()).toBe(true);

      seconds(10);
      noPollNow();

      answer(first, { state: 'pending' });
      expect(service.requestOpen()).toBe(false);
    });

    it('keeps polling at the interval while the answer is pending', () => {
      start();

      answer(pollAfter(5), { state: 'pending' });
      noPollNow();
      answer(pollAfter(5), { state: 'pending' });
      answer(pollAfter(5), { state: 'pending' });

      expect(service.phase()).toBe('waiting');
    });

    it.each([
      [0, 1],
      [-3, 1],
      [Number.NaN, 5],
      [500, 60],
    ])('reads the interval %s as %s seconds (at least one, at most sixty, five when it is no number)', (given, used) => {
      start({ ...STARTED, pollIntervalSeconds: given });

      seconds(used - 1);
      noPollNow();

      answer(pollAfter(1), { state: 'pending' });
    });

    it('counts the remaining seconds down and never below zero', () => {
      start({ ...STARTED, expiresInSeconds: 3, pollIntervalSeconds: 60 });

      second();
      expect(service.remainingSeconds()).toBe(2);
      seconds(2);
      expect(service.remainingSeconds()).toBe(0);
      second();
      expect(service.remainingSeconds()).toBe(0);
    });

    it('ends as created, hands over the answer, reads the list again and stops asking', () => {
      start();

      answer(pollAfter(5), CREATED);

      expect(service.phase()).toBe('done');
      expect(service.completion()).toEqual(CREATED);
      expect(service.messageKey()).toBeNull();
      expect(service.requestOpen()).toBe(false);
      expect(page.load).toHaveBeenCalledTimes(1);
      expect(wait.pendingCount).toBe(0);
    });

    it('ends as renewed in the same way', () => {
      service.startRenew('acc-9');
      http.expectOne(RENEW_URL).flush(STARTED, { status: 201, statusText: 'Created' });

      answer(pollAfter(5), RENEWED);

      expect(service.phase()).toBe('done');
      expect(service.completion()).toEqual(RENEWED);
      expect(page.load).toHaveBeenCalledTimes(1);
    });

    it.each([
      ['denied', 'discourse-add.state.denied'],
      ['expired', 'discourse-add.state.expired'],
      ['alreadyExists', 'discourse-add.state.already-exists'],
      ['wrongAccount', 'discourse-add.state.wrong-account'],
      ['scopeNotAllowed', 'discourse-add.state.scope-not-allowed'],
      ['failed', 'discourse-add.state.failed'],
    ])('ends as %s with its own sentence and stops asking, without a cancel', (state, key) => {
      start();

      answer(pollAfter(5), { state });

      expect(service.phase()).toBe('failed');
      expect(service.messageKey()).toBe(key);
      expect(service.completion()).toBeNull();
      expect(wait.pendingCount).toBe(0);
      service.cancel();
      http.expectNone({ method: 'DELETE', url: CANCEL_URL });
      expect(page.load).not.toHaveBeenCalled();
    });

    it.each([{ state: 'somethingNew' }, { state: 'constructor' }, { state: 'created' }, { state: 'renewed' }, {}, null])(
      'ends as failed for the answer %j, which is no state it knows or lacks the account',
      (body) => {
        start();

        answer(pollAfter(5), body);

        http.expectOne({ method: 'DELETE', url: CANCEL_URL }).flush(null, { status: 204, statusText: 'No Content' });
        expect(service.phase()).toBe('failed');
        expect(service.messageKey()).toBe('discourse-add.state.failed');
        expect(page.load).not.toHaveBeenCalled();
      },
    );

    it('does not mind a failing cancel after an answer it does not know', () => {
      start();

      answer(pollAfter(5), { state: 'somethingNew' });

      http.expectOne({ method: 'DELETE', url: CANCEL_URL }).error(new ProgressEvent('error'));
      expect(service.phase()).toBe('failed');
      expect(service.messageKey()).toBe('discourse-add.state.failed');
    });

    it('treats a 404 as expired and cancels nothing', () => {
      start();

      fail(pollAfter(5), 404);

      expect(service.phase()).toBe('failed');
      expect(service.messageKey()).toBe('discourse-add.state.expired');
      service.cancel();
      http.expectNone({ method: 'DELETE', url: CANCEL_URL });
    });

    it('ends without a text on a 401 and cancels nothing', () => {
      start();

      fail(pollAfter(5), 401);

      expect(service.phase()).toBe('failed');
      expect(service.messageKey()).toBeNull();
      service.cancel();
      http.expectNone({ method: 'DELETE', url: CANCEL_URL });
    });

    it.each([400, 403, 409, 502])('ends as failed on the refusal %s and gives the slot back with a cancel, sent once', (status) => {
      start();

      fail(pollAfter(5), status);

      http.expectOne({ method: 'DELETE', url: CANCEL_URL }).flush(null, { status: 204, statusText: 'No Content' });
      expect(service.phase()).toBe('failed');
      expect(service.messageKey()).not.toBeNull();
      service.cancel();
      http.expectNone({ method: 'DELETE', url: CANCEL_URL });
    });

    it('says errors.generic for a 400 and does not mind a failing cancel', () => {
      start();

      fail(pollAfter(5), 400);

      http.expectOne({ method: 'DELETE', url: CANCEL_URL }).error(new ProgressEvent('error'));
      expect(service.messageKey()).toBe('errors.generic');
    });
  });

  describe('the forum slows the attempt down', () => {
    it('waits as long as the forum asked, says so, and then keeps polling', () => {
      start();

      answer(pollAfter(5), { state: 'rateLimited', retryAfterSeconds: 20 });

      expect(service.slowedDown()).toBe(true);
      expect(service.phase()).toBe('waiting');
      seconds(19);
      noPollNow();
      answer(pollAfter(1), { state: 'pending' });
      expect(service.slowedDown()).toBe(false);
    });

    it.each([
      [undefined, 5],
      [0, 5],
      [-4, 5],
      [100000, 600],
    ])('waits for %s given seconds as %s', (given, used) => {
      start({ ...STARTED, expiresInSeconds: 1700 });

      answer(pollAfter(5), { state: 'rateLimited', retryAfterSeconds: given });

      seconds(used - 1);
      noPollNow();
      answer(pollAfter(1), { state: 'pending' });
    });

    it('never waits beyond the end of the attempt, so the last answer is still asked for', () => {
      start({ ...STARTED, expiresInSeconds: 12 });

      answer(pollAfter(5), { state: 'rateLimited', retryAfterSeconds: 500 });

      seconds(6);
      noPollNow();
      answer(pollAfter(1), { state: 'expired' });
      expect(service.messageKey()).toBe('discourse-add.state.expired');
    });

    it('waits one interval, not one second, when the forum slows down after the end of the code', () => {
      start({ ...STARTED, expiresInSeconds: 6, pollIntervalSeconds: 5 });
      const open = pollAfter(5);
      seconds(3);

      answer(open, { state: 'rateLimited', retryAfterSeconds: 20 });

      seconds(2);
      noPollNow();
    });
  });

  describe('failures on the way', () => {
    it('tries again after one passing failure and after two', () => {
      start();

      fail(pollAfter(5), 0);
      expect(service.phase()).toBe('waiting');
      expect(service.failures()).toBe(1);

      fail(pollAfter(5), 503);
      expect(service.failures()).toBe(2);
      expect(service.phase()).toBe('waiting');

      answer(pollAfter(5), { state: 'pending' });
      expect(service.failures()).toBe(0);
    });

    it('stops asking after three in a row, says that Distill is not reachable, and keeps the countdown', () => {
      start();

      fail(pollAfter(5), 0);
      fail(pollAfter(5), 0);
      fail(pollAfter(5), 0);

      expect(service.phase()).toBe('connection-problem');
      expect(service.messageKey()).toBe('discourse-add.status.connection-lost');
      seconds(10);
      noPollNow();
      expect(service.remainingSeconds()).toBe(600 - 25);
    });

    it('says that Distill reported an error after three server errors', () => {
      start();

      fail(pollAfter(5), 500);
      fail(pollAfter(5), 500);
      fail(pollAfter(5), 500);

      expect(service.messageKey()).toBe('discourse-add.status.server-error');
    });

    it('asks again at once when the owner retries, and counts again from zero', () => {
      start();
      fail(pollAfter(5), 0);
      fail(pollAfter(5), 0);
      fail(pollAfter(5), 0);

      service.retryAfterConnectionProblem();

      expect(service.phase()).toBe('waiting');
      expect(service.messageKey()).toBeNull();
      expect(service.failures()).toBe(0);
      answer(pollAfter(1), CREATED);
      expect(service.phase()).toBe('done');
    });

    it('does nothing on a retry outside a connection problem', () => {
      start();

      service.retryAfterConnectionProblem();

      expect(service.phase()).toBe('waiting');
      noPollNow();
    });
  });

  describe('the end of the time', () => {
    it('keeps asking until the end of the code, then waits one interval more, and ends as expired when the forum has not answered', () => {
      start({ ...STARTED, expiresInSeconds: 8, pollIntervalSeconds: 5 });

      answer(pollAfter(5), { state: 'pending' });
      seconds(3);
      expect(service.remainingSeconds()).toBe(0);
      expect(service.phase()).toBe('waiting');
      answer(pollAfter(2), { state: 'pending' });

      seconds(2);
      expect(service.phase()).toBe('waiting');
      second();
      expect(service.phase()).toBe('failed');
      expect(service.messageKey()).toBe('discourse-add.state.expired');
      expect(wait.pendingCount).toBe(0);
      service.cancel();
      http.expectNone({ method: 'DELETE', url: CANCEL_URL });
    });

    it('does not end while a question is still open', () => {
      start({ ...STARTED, expiresInSeconds: 6, pollIntervalSeconds: 5 });

      const open = pollAfter(5);
      seconds(20);

      expect(service.phase()).toBe('waiting');
      answer(open, CREATED);
      expect(service.phase()).toBe('done');
    });
  });

  describe('cancelling', () => {
    it('sends the cancel for a waiting attempt, stops the clock and does it only once', () => {
      start();

      service.cancel();
      service.cancel();

      http.expectOne({ method: 'DELETE', url: CANCEL_URL }).flush(null, { status: 204, statusText: 'No Content' });
      expect(wait.pendingCount).toBe(0);
      expect(service.phase()).toBe('idle');
    });

    it('sends the cancel also during a connection problem', () => {
      start();
      fail(pollAfter(5), 0);
      fail(pollAfter(5), 0);
      fail(pollAfter(5), 0);

      service.cancel();

      http.expectOne({ method: 'DELETE', url: CANCEL_URL }).flush(null, { status: 204, statusText: 'No Content' });
    });

    it('sends nothing before an attempt exists, nor after it was created', () => {
      service.cancel();
      http.expectNone({ method: 'DELETE', url: CANCEL_URL });

      start();
      answer(pollAfter(5), CREATED);
      service.cancel();
      http.expectNone({ method: 'DELETE', url: CANCEL_URL });
    });

    it('does not mind a failing cancel', () => {
      start();

      service.cancel();

      http.expectOne({ method: 'DELETE', url: CANCEL_URL }).error(new ProgressEvent('error'));
    });

    it('reaches the API when the service ends with its dialog, because the cancel has no lifetime of its own', () => {
      const child = createEnvironmentInjector([DiscourseAuthorisationService], TestBed.inject(EnvironmentInjector));
      const own = child.get(DiscourseAuthorisationService);
      own.startNew(REQUEST);
      http.expectOne(START_URL).flush(STARTED, { status: 201, statusText: 'Created' });

      child.destroy();

      http.expectOne({ method: 'DELETE', url: CANCEL_URL }).flush(null, { status: 204, statusText: 'No Content' });
    });

    it('sends no cancel when the service ends after the attempt was created', () => {
      const child = createEnvironmentInjector([DiscourseAuthorisationService], TestBed.inject(EnvironmentInjector));
      const own = child.get(DiscourseAuthorisationService);
      own.startNew(REQUEST);
      http.expectOne(START_URL).flush(STARTED, { status: 201, statusText: 'Created' });
      seconds(5);
      http.expectOne(POLL_URL).flush(CREATED);

      child.destroy();

      http.expectNone({ method: 'DELETE', url: CANCEL_URL });
    });
  });

  describe('the tab comes back to the front', () => {
    const visibility = (state: DocumentVisibilityState): void => {
      vi.spyOn(document, 'visibilityState', 'get').mockReturnValue(state);
      document.dispatchEvent(new Event('visibilitychange'));
    };

    afterEach(() => vi.restoreAllMocks());

    it('asks at once, before the interval is over, because the forum keeps the answer only about a minute', () => {
      start();
      seconds(2);
      noPollNow();

      visibility('visible');

      answer(http.expectOne({ method: 'POST', url: POLL_URL }), CREATED);
      expect(service.phase()).toBe('done');
    });

    it('does not ask when the tab goes to the background', () => {
      start();

      visibility('hidden');

      noPollNow();
    });

    it('never opens a second question while one is open', () => {
      start();
      const open = pollAfter(5);

      visibility('visible');

      noPollNow();
      answer(open, { state: 'pending' });
    });

    it('does not ask before a start and after the end', () => {
      visibility('visible');
      noPollNow();

      start();
      answer(pollAfter(5), { state: 'denied' });
      visibility('visible');
      noPollNow();
    });

    it('does not ask while the forum asked to wait', () => {
      start();
      answer(pollAfter(5), { state: 'rateLimited', retryAfterSeconds: 20 });

      visibility('visible');

      noPollNow();
    });

    it('does not ask during a connection problem', () => {
      start();
      fail(pollAfter(5), 0);
      fail(pollAfter(5), 0);
      fail(pollAfter(5), 0);

      visibility('visible');

      noPollNow();
    });

    it('takes its listener away when the service ends', () => {
      const child = createEnvironmentInjector([DiscourseAuthorisationService], TestBed.inject(EnvironmentInjector));
      const own = child.get(DiscourseAuthorisationService);
      own.startNew(REQUEST);
      http.expectOne(START_URL).flush(STARTED, { status: 201, statusText: 'Created' });
      child.destroy();
      http.expectOne({ method: 'DELETE', url: CANCEL_URL }).flush(null, { status: 204, statusText: 'No Content' });

      visibility('visible');

      noPollNow();
    });
  });

  describe('starting again', () => {
    it('cancels the pending attempt first and then starts with the same request', () => {
      start();

      service.restart();

      http.expectOne({ method: 'DELETE', url: CANCEL_URL }).flush(null, { status: 204, statusText: 'No Content' });
      const again = http.expectOne({ method: 'POST', url: START_URL });
      expect(again.request.body).toEqual(REQUEST);
      again.flush({ ...STARTED, authorisationId: 'a-2' }, { status: 201, statusText: 'Created' });
      expect(service.started()?.authorisationId).toBe('a-2');
    });

    it('starts again after a final state without a cancel, and also for a renewal', () => {
      service.startRenew('acc-9');
      http.expectOne(RENEW_URL).flush(STARTED, { status: 201, statusText: 'Created' });
      answer(pollAfter(5), { state: 'denied' });

      service.restart();

      http.expectNone({ method: 'DELETE', url: CANCEL_URL });
      http.expectOne({ method: 'POST', url: RENEW_URL }).flush(STARTED, { status: 201, statusText: 'Created' });
      expect(service.phase()).toBe('waiting');
      expect(service.messageKey()).toBeNull();
      expect(service.completion()).toBeNull();
    });

    it('does nothing without an earlier start', () => {
      service.restart();

      expect(service.phase()).toBe('idle');
    });

    it('drops the answer of the earlier attempt when it arrives after the restart', () => {
      start();
      const late = pollAfter(5);

      service.restart();
      http.expectOne({ method: 'DELETE', url: CANCEL_URL }).flush(null, { status: 204, statusText: 'No Content' });
      http.expectOne(START_URL).flush({ ...STARTED, authorisationId: 'a-2' }, { status: 201, statusText: 'Created' });

      expect(late.cancelled).toBe(true);
      expect(service.phase()).toBe('waiting');
      expect(page.load).not.toHaveBeenCalled();
    });
  });
});
