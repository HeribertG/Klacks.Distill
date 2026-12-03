// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { createEnvironmentInjector, EnvironmentInjector } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { MisskeyAuthorisationStarted } from '../../domain/models/misskey/misskey-authorisation-started.interface';
import { StartMisskeyAuthorisationRequest } from '../../domain/models/misskey/start-misskey-authorisation-request.interface';
import { ManualWait } from '../../testing/manual-wait.testing';
import { MailboxesPageService } from '../mailboxes/mailboxes-page.service';
import { CLOCK } from '../polling/clock.token';
import { WAIT } from '../polling/wait.token';
import { MisskeyAuthorisationService } from './misskey-authorisation.service';

type FlushBody = Parameters<TestRequest['flush']>[0];

const START_URL = '/api/misskey-accounts/authorisations';
const RENEW_URL = '/api/misskey-accounts/acc-9/authorisations';
const POLL_URL = '/api/misskey-accounts/authorisations/a-1/poll';
const CANCEL_URL = '/api/misskey-accounts/authorisations/a-1';
const NOW_MS = Date.parse('2026-12-03T10:00:00Z');
const AUTHORIZE_URL =
  'https://misskey.example/miauth/0f1e2d3c-aaaa-4bbb-8ccc-123456789abc?name=Klacks%20Distill%20%28read-only%29&permission=read:notifications,read:chat';
const STARTED: MisskeyAuthorisationStarted = {
  authorisationId: 'a-1',
  authorizeUrl: AUTHORIZE_URL,
  expiresInSeconds: 600,
  pollIntervalSeconds: 5,
};
const REQUEST: StartMisskeyAuthorisationRequest = { server: 'misskey.example', processingMode: 'Distill', notifyPreviewEnabled: true };
const CREATED = { state: 'created', accountId: 'acc-1', server: 'misskey.example', userName: 'anna' };
const RENEWED = { state: 'renewed', accountId: 'acc-9' };

describe('MisskeyAuthorisationService', () => {
  let http: HttpTestingController;
  let wait: ManualWait;
  let now: number;
  let service: MisskeyAuthorisationService;
  let page: { load: ReturnType<typeof vi.fn> };

  beforeEach(() => {
    wait = new ManualWait();
    now = NOW_MS;
    page = { load: vi.fn() };
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        MisskeyAuthorisationService,
        { provide: MailboxesPageService, useValue: page },
        { provide: WAIT, useValue: wait.wait },
        { provide: CLOCK, useValue: () => now },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    service = TestBed.inject(MisskeyAuthorisationService);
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
  const cancelled = (): void => http.expectOne({ method: 'DELETE', url: CANCEL_URL }).flush(null, { status: 204, statusText: 'No Content' });

  describe('the start', () => {
    it('sends the request without any token field, then waits with the countdown at the full time and the safe link', () => {
      service.startNew(REQUEST);

      const request = http.expectOne({ method: 'POST', url: START_URL });
      expect(request.request.body).toEqual(REQUEST);
      expect(service.phase()).toBe('starting');
      expect(service.requestOpen()).toBe(true);

      request.flush(STARTED, { status: 201, statusText: 'Created' });

      expect(service.phase()).toBe('waiting');
      expect(service.authorizeLink()).toBe(new URL(AUTHORIZE_URL).href);
      expect(service.requestOpen()).toBe(false);
      expect(service.remainingSeconds()).toBe(600);
      expect(service.refusalKey()).toBeNull();
    });

    it('renews with an empty body on the account of the renewal and checks the link against the stored host', () => {
      service.startRenew('acc-9', 'misskey.example');

      const request = http.expectOne({ method: 'POST', url: RENEW_URL });
      expect(request.request.body).toBeNull();
      request.flush(STARTED, { status: 201, statusText: 'Created' });

      expect(service.phase()).toBe('waiting');
    });

    it.each([
      [400, 'misskey-add.error.invalid'],
      [409, 'misskey-add.error.too-many'],
      [413, 'misskey-add.error.invalid'],
      [502, 'misskey-add.error.unreachable'],
      [500, 'errors.generic'],
    ])('goes back to the start with the sentence for the refusal %s', (status, key) => {
      service.startNew(REQUEST);

      fail(http.expectOne(START_URL), status);

      expect(service.phase()).toBe('idle');
      expect(service.refusalKey()).toBe(key);
      expect(service.requestOpen()).toBe(false);
      expect(wait.pendingCount).toBe(0);
    });

    it.each([
      ['notMisskey', 'misskey-add.error.not-misskey'],
      ['tooOld', 'misskey-add.error.too-old'],
      ['somethingElse', 'errors.generic'],
    ])('names the reason %s of a 424', (reason, key) => {
      service.startNew(REQUEST);

      fail(http.expectOne(START_URL), 424, { reason });

      expect(service.refusalKey()).toBe(key);
    });

    it('keeps the wait of a 429', () => {
      service.startNew(REQUEST);

      http.expectOne(START_URL).flush(null, { status: 429, statusText: 'Too Many Requests', headers: { 'Retry-After': '45' } });

      expect(service.refusalKey()).toBe('misskey-add.error.rate-limited-wait');
      expect(service.refusalSeconds()).toBe(45);
    });

    it('uses the renewal sentences for the 404 and the 409 of a renewal', () => {
      service.startRenew('acc-9', 'misskey.example');
      fail(http.expectOne(RENEW_URL), 404);
      expect(service.refusalKey()).toBe('mailboxes.error.gone');

      service.startRenew('acc-9', 'misskey.example');
      fail(http.expectOne(RENEW_URL), 409);
      expect(service.refusalKey()).toBe('misskey-add.error.renew-conflict');
    });

    it('ends without a text on a 401, because the sign-in page takes over, and cancels nothing', () => {
      service.startNew(REQUEST);

      fail(http.expectOne(START_URL), 401);

      expect(service.phase()).toBe('failed');
      expect(service.messageKey()).toBeNull();
      expect(service.refusalKey()).toBeNull();
    });

    it.each([
      ['an empty id', { ...STARTED, authorisationId: '' }, false],
      ['no time', { ...STARTED, expiresInSeconds: 0 }, true],
      ['a time of more than half an hour', { ...STARTED, expiresInSeconds: 1801 }, true],
      ['no link', { ...STARTED, authorizeUrl: '' }, true],
      ['a link to another host', { ...STARTED, authorizeUrl: AUTHORIZE_URL.replace('misskey.example', 'evil.example') }, true],
      ['a link with more permissions', { ...STARTED, authorizeUrl: AUTHORIZE_URL.replace('read:chat', 'read:chat,write:notes') }, true],
      ['nothing', null, false],
    ])('refuses a start answer with %s, shows no link, asks nothing and gives the place back when it has an id', (_name, body, hasId) => {
      service.startNew(REQUEST);

      http.expectOne(START_URL).flush(body, { status: 201, statusText: 'Created' });
      if (hasId) cancelled();

      expect(service.phase()).toBe('idle');
      expect(service.refusalKey()).toBe('misskey-add.error.start-invalid');
      expect(service.authorizeLink()).toBeNull();
      expect(wait.pendingCount).toBe(0);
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

      expect(service.phase()).toBe('waiting');
    });

    it.each([
      [0, 1],
      [Number.NaN, 5],
      [500, 60],
    ])('reads the interval %s as %s seconds', (given, used) => {
      start({ ...STARTED, pollIntervalSeconds: given });

      seconds(used - 1);
      noPollNow();

      answer(pollAfter(1), { state: 'pending' });
    });

    it('ends as created, hands over the answer, reads the list again and stops asking', () => {
      start();

      answer(pollAfter(5), CREATED);

      expect(service.phase()).toBe('done');
      expect(service.completion()).toEqual(CREATED);
      expect(service.authorizeLink()).toBeNull();
      expect(page.load).toHaveBeenCalledTimes(1);
      expect(wait.pendingCount).toBe(0);
    });

    it('ends as renewed in the same way', () => {
      service.startRenew('acc-9', 'misskey.example');
      http.expectOne(RENEW_URL).flush(STARTED, { status: 201, statusText: 'Created' });

      answer(pollAfter(5), RENEWED);

      expect(service.phase()).toBe('done');
      expect(service.completion()).toEqual(RENEWED);
    });

    it.each([
      ['expired', 'misskey-add.state.expired'],
      ['alreadyExists', 'misskey-add.state.already-exists'],
      ['wrongAccount', 'misskey-add.state.wrong-account'],
      ['missingPermission', 'misskey-add.state.missing-permission'],
      ['failed', 'misskey-add.state.failed'],
    ])('ends as %s with its own sentence and stops asking, without a cancel', (state, key) => {
      start();

      answer(pollAfter(5), { state });

      expect(service.phase()).toBe('failed');
      expect(service.messageKey()).toBe(key);
      expect(service.authorizeLink()).toBeNull();
      expect(wait.pendingCount).toBe(0);
      service.cancel();
      http.expectNone({ method: 'DELETE', url: CANCEL_URL });
    });

    it.each([{ state: 'denied' }, { state: 'constructor' }, { state: 'created' }, { state: 'renewed' }, {}, null])(
      'ends as failed for the answer %j, which is no state of Misskey or lacks the account, and gives the place back',
      (body) => {
        start();

        answer(pollAfter(5), body);

        cancelled();
        expect(service.phase()).toBe('failed');
        expect(service.messageKey()).toBe('misskey-add.state.failed');
        expect(page.load).not.toHaveBeenCalled();
      },
    );

    it('treats a 404 as expired (ran out or refused) and cancels nothing', () => {
      start();

      fail(pollAfter(5), 404);

      expect(service.messageKey()).toBe('misskey-add.state.expired');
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

    it.each([400, 403, 409, 502])('ends as failed on the refusal %s and gives the place back with one cancel', (status) => {
      start();

      fail(pollAfter(5), status);

      cancelled();
      expect(service.phase()).toBe('failed');
      service.cancel();
      http.expectNone({ method: 'DELETE', url: CANCEL_URL });
    });
  });

  describe('the server slows the attempt down', () => {
    it('waits as long as the server asked, says so, and then keeps polling', () => {
      start();

      answer(pollAfter(5), { state: 'rateLimited', retryAfterSeconds: 20 });

      expect(service.slowedDown()).toBe(true);
      expect(service.phase()).toBe('waiting');
      seconds(19);
      noPollNow();
      answer(pollAfter(1), { state: 'pending' });
      expect(service.slowedDown()).toBe(false);
    });

    it('never waits beyond the end of the attempt', () => {
      start({ ...STARTED, expiresInSeconds: 12 });

      answer(pollAfter(5), { state: 'rateLimited', retryAfterSeconds: 500 });

      seconds(6);
      noPollNow();
      answer(pollAfter(1), { state: 'expired' });
      expect(service.messageKey()).toBe('misskey-add.state.expired');
    });
  });

  describe('failures on the way', () => {
    it('stops asking after three passing failures in a row, says that Distill is not reachable, and asks again on retry', () => {
      start();
      fail(pollAfter(5), 0);
      fail(pollAfter(5), 0);
      fail(pollAfter(5), 0);

      expect(service.phase()).toBe('connection-problem');
      expect(service.messageKey()).toBe('misskey-add.status.connection-lost');
      seconds(10);
      noPollNow();

      service.retryAfterConnectionProblem();

      expect(service.failures()).toBe(0);
      answer(pollAfter(1), CREATED);
      expect(service.phase()).toBe('done');
    });

    it('says that Distill reported an error after three server errors', () => {
      start();

      fail(pollAfter(5), 500);
      fail(pollAfter(5), 500);
      fail(pollAfter(5), 500);

      expect(service.messageKey()).toBe('misskey-add.status.server-error');
    });
  });

  describe('the end of the time', () => {
    it('waits one interval after the end and then ends as expired, without a cancel', () => {
      start({ ...STARTED, expiresInSeconds: 8, pollIntervalSeconds: 5 });

      answer(pollAfter(5), { state: 'pending' });
      seconds(3);
      expect(service.remainingSeconds()).toBe(0);
      answer(pollAfter(2), { state: 'pending' });

      seconds(2);
      expect(service.phase()).toBe('waiting');
      second();
      expect(service.phase()).toBe('failed');
      expect(service.messageKey()).toBe('misskey-add.state.expired');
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
    it('sends the cancel for a waiting attempt once, stops the clock and forgets the link', () => {
      start();

      service.cancel();
      service.cancel();

      cancelled();
      expect(wait.pendingCount).toBe(0);
      expect(service.phase()).toBe('idle');
      expect(service.authorizeLink()).toBeNull();
    });

    it('sends nothing before an attempt exists, nor after it was created', () => {
      service.cancel();
      http.expectNone({ method: 'DELETE', url: CANCEL_URL });

      start();
      answer(pollAfter(5), CREATED);
      service.cancel();
      http.expectNone({ method: 'DELETE', url: CANCEL_URL });
    });

    it('reaches the API when the service ends with its dialog', () => {
      const child = createEnvironmentInjector([MisskeyAuthorisationService], TestBed.inject(EnvironmentInjector));
      child.get(MisskeyAuthorisationService).startNew(REQUEST);
      http.expectOne(START_URL).flush(STARTED, { status: 201, statusText: 'Created' });

      child.destroy();

      cancelled();
    });
  });

  describe('the tab comes back to the front', () => {
    const visibility = (state: DocumentVisibilityState): void => {
      vi.spyOn(document, 'visibilityState', 'get').mockReturnValue(state);
      document.dispatchEvent(new Event('visibilitychange'));
    };

    afterEach(() => vi.restoreAllMocks());

    it('asks at once, before the interval is over, because the owner comes back from the server tab', () => {
      start();
      seconds(2);
      noPollNow();

      visibility('visible');

      answer(http.expectOne({ method: 'POST', url: POLL_URL }), CREATED);
      expect(service.phase()).toBe('done');
    });

    it('does not ask when the tab goes to the background, nor while a question is open, nor while the server asked to wait', () => {
      start();
      visibility('hidden');
      noPollNow();

      const open = pollAfter(5);
      visibility('visible');
      noPollNow();
      answer(open, { state: 'rateLimited', retryAfterSeconds: 20 });

      visibility('visible');
      noPollNow();
    });

    it('takes its listener away when the service ends', () => {
      const child = createEnvironmentInjector([MisskeyAuthorisationService], TestBed.inject(EnvironmentInjector));
      child.get(MisskeyAuthorisationService).startNew(REQUEST);
      http.expectOne(START_URL).flush(STARTED, { status: 201, statusText: 'Created' });
      child.destroy();
      cancelled();

      visibility('visible');

      noPollNow();
    });
  });

  describe('starting again', () => {
    it('cancels the pending attempt first and then starts with the same request', () => {
      start();

      service.restart();

      cancelled();
      const again = http.expectOne({ method: 'POST', url: START_URL });
      expect(again.request.body).toEqual(REQUEST);
      again.flush({ ...STARTED, authorisationId: 'a-2' }, { status: 201, statusText: 'Created' });
      expect(service.phase()).toBe('waiting');
    });

    it('starts a renewal again after a final state without a cancel', () => {
      service.startRenew('acc-9', 'misskey.example');
      http.expectOne(RENEW_URL).flush(STARTED, { status: 201, statusText: 'Created' });
      answer(pollAfter(5), { state: 'expired' });

      service.restart();

      http.expectNone({ method: 'DELETE', url: CANCEL_URL });
      http.expectOne({ method: 'POST', url: RENEW_URL }).flush(STARTED, { status: 201, statusText: 'Created' });
      expect(service.phase()).toBe('waiting');
      expect(service.messageKey()).toBeNull();
    });

    it('drops the answer of the earlier attempt when it arrives after the restart', () => {
      start();
      const late = pollAfter(5);

      service.restart();
      cancelled();
      http.expectOne(START_URL).flush({ ...STARTED, authorisationId: 'a-2' }, { status: 201, statusText: 'Created' });

      expect(late.cancelled).toBe(true);
      expect(page.load).not.toHaveBeenCalled();
    });
  });
});
