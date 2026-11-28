// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { createEnvironmentInjector, EnvironmentInjector } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { MailboxesPageService } from '../mailboxes/mailboxes-page.service';
import { CLOCK } from '../polling/clock.token';
import { WAIT } from '../polling/wait.token';
import { ManualWait } from '../../testing/manual-wait.testing';
import { TelegramSignInService } from './telegram-sign-in.service';
import { TelegramSignInStart } from './telegram-sign-in-start.type';

type FlushBody = Parameters<TestRequest['flush']>[0];

const START_URL = '/api/telegram-sign-ins';
const RENEW_URL = '/api/telegram-sign-ins/accounts/a-9';
const CODE_URL = '/api/telegram-sign-ins/s-1/code';
const RESEND_URL = '/api/telegram-sign-ins/s-1/code/resend';
const PASSWORD_URL = '/api/telegram-sign-ins/s-1/password';
const CANCEL_URL = '/api/telegram-sign-ins/s-1/cancel';
const NOW_MS = Date.parse('2026-11-28T10:00:00Z');
const STARTED = { signInId: 's-1', codeDelivery: 'App', expiresUtc: '2026-11-28T10:10:00Z', resendAfterSeconds: 45 };
const CREATED = { accountId: 'a-1', renewed: false, displayName: 'Telegram' };
const RENEWED = { accountId: 'a-9', renewed: true, displayName: 'Mein Telegram' };
const HASH = '0123456789abcdef0123456789abcdef';
const PHONE = '+41791234567';
const CODE = '58213';
const PASSWORD = 'zwei Schritte geheim';
const NEW: TelegramSignInStart = { mode: 'new', body: { displayName: '', apiId: '2040', apiHash: HASH, phoneNumber: PHONE } };
const RENEW: TelegramSignInStart = { mode: 'renew', accountId: 'a-9', body: { phoneNumber: PHONE } };
const OK = { status: 200, statusText: 'OK' };
const CREATED_STATUS = { status: 201, statusText: 'Created' };
const NO_CONTENT = { status: 204, statusText: 'No Content' };
const WAITING = { 'X-Distill-Sign-In': 'waiting' };
const ENDED = { 'X-Distill-Sign-In': 'ended' };
const refused = (kind: string): { kind: string } => ({ kind });

describe('TelegramSignInService', () => {
  let http: HttpTestingController;
  let wait: ManualWait;
  let now: number;
  let service: TelegramSignInService;
  let pageEnded: boolean;
  let page: { load: ReturnType<typeof vi.fn>; gone: () => boolean };

  beforeEach(() => {
    wait = new ManualWait();
    now = NOW_MS;
    pageEnded = false;
    page = { load: vi.fn(), gone: () => pageEnded };
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        TelegramSignInService,
        { provide: MailboxesPageService, useValue: page },
        { provide: WAIT, useValue: wait.wait },
        { provide: CLOCK, useValue: () => now },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    service = TestBed.inject(TelegramSignInService);
  });

  afterEach(() => http.verify());

  const start = (body: FlushBody = STARTED): void => {
    service.requestCode(NEW);
    http.expectOne({ method: 'POST', url: START_URL }).flush(body);
  };
  const code = (): TestRequest => {
    service.submitCode(CODE);
    return http.expectOne({ method: 'POST', url: CODE_URL });
  };
  const fail = (request: TestRequest, status: number, body: FlushBody = null, headers: Record<string, string> = {}): void =>
    request.flush(body, { status, statusText: 'failure', headers });

  describe('the code request', () => {
    it('sends the body of a new account, says that a request is open, then waits for the code', () => {
      service.requestCode(NEW);

      const request = http.expectOne({ method: 'POST', url: START_URL });
      expect(request.request.body).toEqual(NEW.body);
      expect(service.requestOpen()).toBe(true);
      request.flush(STARTED);

      expect(service.requestOpen()).toBe(false);
      expect(service.phase()).toBe('code');
      expect(service.started()?.signInId).toBe('s-1');
    });

    it('renews with POST /api/telegram-sign-ins/accounts/{id} and only the phone number', () => {
      service.requestCode(RENEW);

      const request = http.expectOne({ method: 'POST', url: RENEW_URL });
      expect(request.request.body).toEqual({ phoneNumber: PHONE });
      request.flush(STARTED);

      expect(service.phase()).toBe('code');
    });

    it('starts the resend countdown at the resendAfterSeconds of the answer and counts down through the clock', () => {
      start();

      expect(service.resendSeconds()).toBe(45);
      now += 25_000;
      wait.elapse();
      expect(service.resendSeconds()).toBe(20);
      now += 20_000;
      wait.elapse();
      expect(service.resendSeconds()).toBe(0);
    });

    it.each([[{ ...STARTED, resendAfterSeconds: undefined }], [{ ...STARTED, resendAfterSeconds: 'soon' }], [{ ...STARTED, resendAfterSeconds: 99999 }]])(
      'starts no countdown of its own when the answer names no usable wait (%j), and still waits for the code',
      (body) => {
        start(body);

        expect(service.phase()).toBe('code');
        expect(service.resendSeconds()).toBe(0);
      },
    );

    it('goes straight to done when the code request itself signed in (201), and reloads the list', () => {
      service.requestCode(NEW);
      http.expectOne(START_URL).flush(CREATED, CREATED_STATUS);

      expect(service.phase()).toBe('done');
      expect(service.completed()).toEqual(CREATED);
      expect(page.load).toHaveBeenCalledTimes(1);
    });

    it.each([
      ['2026-11-28T09:59:59Z'],
      ['2026-11-28T10:11:01Z'],
      ['not a time'],
    ])('cancels a sign-in whose expiry %s does not fit and asks to check the clock', (expiresUtc) => {
      start({ ...STARTED, expiresUtc });

      http.expectOne({ method: 'POST', url: CANCEL_URL }).flush(null, NO_CONTENT);
      expect(service.phase()).toBe('ready');
      expect(service.problem()?.key).toBe('telegram-sign-in.error.clock');
    });

    it('takes an answer of neither shape for unclear and reloads the list', () => {
      start({ something: 'else' });

      expect(service.phase()).toBe('unclear');
      expect(service.problem()?.key).toBe('telegram-sign-in.error.unclear');
      expect(page.load).toHaveBeenCalled();
    });

    it.each([
      ['a delivery that is not text', { signInId: 's-1', codeDelivery: 5, expiresUtc: '2026-11-28T10:10:00Z' }],
      ['an expiry that is missing', { signInId: 's-1', codeDelivery: 'App' }],
      ['an expiry that is not text', { signInId: 's-1', codeDelivery: 'App', expiresUtc: null }],
    ])('keeps the sign-in id of a start answer with %s, takes it for unclear and cancels it exactly once on leaving', (_label, body) => {
      start(body);

      expect(service.phase()).toBe('unclear');
      expect(service.problem()?.key).toBe('telegram-sign-in.error.unclear');
      expect(service.started()).toBeNull();
      http.expectNone(CANCEL_URL);

      service.abandon();
      http.expectOne({ method: 'POST', url: CANCEL_URL }).flush(null, NO_CONTENT);
      service.abandon();
      service.stop();
      http.expectNone(CANCEL_URL);
    });

    it('sends no cancel for an unclear start answer without a sign-in id', () => {
      start({ codeDelivery: 'App', expiresUtc: '2026-11-28T10:10:00Z' });

      expect(service.phase()).toBe('unclear');
      service.abandon();
      http.expectNone(CANCEL_URL);
    });

    it('restarts at the entry after wrong credentials, with the sentence of the table', () => {
      service.requestCode(NEW);
      fail(http.expectOne(START_URL), 422, refused('ApiCredentialsInvalid'));

      expect(service.phase()).toBe('ready');
      expect(service.problem()?.effect).toBe('restart');
      expect(service.problem()?.returnTo).toBe('entry');
      expect(service.problem()?.key).toBe('telegram-sign-in.error.api-credentials');
      http.expectNone(CANCEL_URL);
    });

    it('clears the sentence of a restart on request, but never the sentence of a waiting sign-in', () => {
      service.requestCode(NEW);
      fail(http.expectOne(START_URL), 422, refused('PhoneNumberInvalid'));
      service.clearProblem();
      expect(service.problem()).toBeNull();

      start();
      fail(code(), 422, refused('CodeInvalid'), WAITING);
      service.clearProblem();
      expect(service.problem()?.key).toBe('telegram-sign-in.error.code-invalid');
    });

    it('says that two sign-ins already wait, and sends no cancel because no sign-in was started', () => {
      service.requestCode(NEW);
      fail(http.expectOne(START_URL), 429, refused('TooManyWaiting'));

      expect(service.phase()).toBe('ready');
      expect(service.problem()?.key).toBe('telegram-sign-in.error.too-many-waiting');
      service.abandon();
      http.expectNone(CANCEL_URL);
    });

    it('takes the wait of the closed sign-in gate for the sentence of the restart', () => {
      service.requestCode(RENEW);
      fail(http.expectOne(RENEW_URL), 429, null, { 'Retry-After': '90' });

      expect(service.phase()).toBe('ready');
      expect(service.problem()?.key).toBe('telegram-sign-in.error.rate-limited');
      expect(service.problem()?.retryAfterSeconds).toBe(90);
    });

    it('ignores a second code request while the first is open', () => {
      service.requestCode(NEW);
      service.requestCode(NEW);

      expect(http.match({ method: 'POST', url: START_URL })).toHaveLength(1);
    });
  });

  describe('the code', () => {
    it('sends the code and finishes on 201, without a log-out line', () => {
      start();
      const request = code();
      expect(request.request.body).toEqual({ code: CODE });
      request.flush(CREATED, { ...CREATED_STATUS, headers: ENDED });

      expect(service.phase()).toBe('done');
      expect(service.remoteLogout()).toBe('none');
      expect(page.load).toHaveBeenCalledTimes(1);
    });

    it.each([
      ['done', 'done'],
      ['failed', 'failed'],
    ])('reads the log-out header %s of a renewal', (header, expected) => {
      service.requestCode(RENEW);
      http.expectOne(RENEW_URL).flush(STARTED);
      code().flush(RENEWED, { ...OK, headers: { 'X-Distill-Remote-Logout': header, ...ENDED } });

      expect(service.completed()).toEqual(RENEWED);
      expect(service.remoteLogout()).toBe(expected);
    });

    it('reads the log-out header of a renewal that Telegram signed in without a code (200 on the start)', () => {
      service.requestCode(RENEW);
      http.expectOne(RENEW_URL).flush(RENEWED, { ...OK, headers: { 'X-Distill-Remote-Logout': 'failed' } });

      expect(service.phase()).toBe('done');
      expect(service.remoteLogout()).toBe('failed');
      http.expectNone(CANCEL_URL);
    });

    it('goes to the password on 202', () => {
      start();
      code().flush({ next: 'Password' }, { status: 202, statusText: 'Accepted', headers: WAITING });

      expect(service.phase()).toBe('password');
    });

    it('stays after every wrong code the API still waits for, however many there are, and never counts', () => {
      start();
      for (let attempt = 0; attempt < 4; attempt += 1) {
        fail(code(), 422, refused('CodeInvalid'), WAITING);
        expect(service.phase()).toBe('code');
        expect(service.problem()?.key).toBe('telegram-sign-in.error.code-invalid');
      }
    });

    it('restarts as soon as the API says the sign-in ended, also after the first wrong code, without a cancel', () => {
      start();
      fail(code(), 422, refused('CodeInvalid'), ENDED);

      expect(service.phase()).toBe('ready');
      expect(service.problem()?.key).toBe('telegram-sign-in.error.code-tries');
      service.abandon();
      http.expectNone(CANCEL_URL);
    });

    it('goes back to the code screen when the password route says Telegram still waits for the code', () => {
      start();
      code().flush({ next: 'Password' }, { status: 202, statusText: 'Accepted', headers: WAITING });
      service.submitPassword(PASSWORD);
      fail(http.expectOne(PASSWORD_URL), 409, { title: 'Conflict', status: 409 }, WAITING);

      expect(service.phase()).toBe('code');
      expect(service.problem()?.key).toBe('telegram-sign-in.error.wrong-phase');
    });

    it('is unclear when a refused code has no sign-in header, keeps the sign-in and cancels it on abandon', () => {
      start();
      fail(code(), 422, refused('CodeInvalid'));

      expect(service.phase()).toBe('unclear');
      expect(page.load).toHaveBeenCalled();
      service.abandon();
      http.expectOne({ method: 'POST', url: CANCEL_URL }).flush(null, NO_CONTENT);
    });

    it('cancels the sign-in itself when an answer ends the dialog but the API still waits', () => {
      start();
      fail(code(), 502, null, WAITING);

      expect(service.phase()).toBe('ready');
      http.expectOne({ method: 'POST', url: CANCEL_URL }).flush(null, NO_CONTENT);
    });

    it('is unclear when the code request gets no answer, reloads the list and still cancels on abandon', () => {
      start();
      code().error(new ProgressEvent('error'));

      expect(service.phase()).toBe('unclear');
      expect(page.load).toHaveBeenCalled();
      service.abandon();
      http.expectOne({ method: 'POST', url: CANCEL_URL }).flush(null, NO_CONTENT);
    });

    it('says for a renewal that it is open whether the new sign-in was stored, not that "OK" proves it', () => {
      service.requestCode(RENEW);
      http.expectOne(RENEW_URL).flush(STARTED);
      code().error(new ProgressEvent('error'));

      expect(service.problem()?.key).toBe('telegram-sign-in.error.unclear-renewal');
      service.abandon();
      http.expectOne({ method: 'POST', url: CANCEL_URL }).flush(null, NO_CONTENT);
    });

    it('does not read the list of a page that has ended', () => {
      start();
      const request = code();
      pageEnded = true;
      request.flush(CREATED, { ...CREATED_STATUS, headers: ENDED });

      expect(service.phase()).toBe('done');
      expect(page.load).not.toHaveBeenCalled();
    });

    it('shows the Devices hint when the session may remain, reloads the list and sends no cancel', () => {
      start();
      fail(code(), 502, refused('SessionMayRemain'), ENDED);

      expect(service.problem()?.devicesHint).toBe(true);
      expect(service.phase()).toBe('ready');
      expect(page.load).toHaveBeenCalledTimes(1);
      service.abandon();
      http.expectNone(CANCEL_URL);
    });

    it('keeps neither the code nor the password in any of its signals or fields', () => {
      start();
      fail(code(), 422, refused('CodeInvalid'), WAITING);
      code().flush({ next: 'Password' }, { status: 202, statusText: 'Accepted', headers: WAITING });
      service.submitPassword(PASSWORD);
      fail(http.expectOne(PASSWORD_URL), 422, refused('PasswordInvalid'), WAITING);

      const shown = JSON.stringify([
        service.phase(),
        service.started(),
        service.completed(),
        service.remoteLogout(),
        service.problem(),
        service.requestOpen(),
        service.resent(),
        service.resendSeconds(),
        service.noFurtherDelivery(),
        Object.values(service).filter((value) => typeof value === 'string'),
      ]);
      for (const secret of [CODE, PASSWORD, HASH, PHONE]) expect(shown).not.toContain(secret);
    });

    it('writes nothing into localStorage or sessionStorage during a whole sign-in', () => {
      const setItem = vi.spyOn(Storage.prototype, 'setItem');
      start();
      fail(code(), 422, refused('CodeInvalid'), WAITING);
      code().flush({ next: 'Password' }, { status: 202, statusText: 'Accepted', headers: WAITING });
      service.submitPassword(PASSWORD);
      fail(http.expectOne(PASSWORD_URL), 422, refused('PasswordInvalid'), WAITING);
      service.submitPassword(PASSWORD);
      http.expectOne(PASSWORD_URL).flush(CREATED, { ...CREATED_STATUS, headers: ENDED });

      expect(service.phase()).toBe('done');
      expect(setItem).not.toHaveBeenCalled();
      setItem.mockRestore();
    });

    it('ends the session without a text on 401', () => {
      start();
      fail(code(), 401);

      expect(service.phase()).toBe('session-ended');
      expect(service.problem()).toBeNull();
    });

    it('sends nothing when no sign-in waits for a code', () => {
      service.submitCode('12345');

      http.expectNone(CODE_URL);
    });
  });

  describe('a new code', () => {
    it('is not asked for before the countdown ran out', () => {
      start();
      service.resendCode();

      http.expectNone(RESEND_URL);
    });

    const resendNow = (): TestRequest => {
      now += 45_000;
      wait.elapse();
      service.resendCode();
      return http.expectOne({ method: 'POST', url: RESEND_URL });
    };

    it('is asked for once the countdown ran out, says so, and starts the countdown again at the wait of the 200', () => {
      start();
      resendNow().flush({ resendAfterSeconds: 75 }, { ...OK, headers: WAITING });

      expect(service.resent()).toBe(true);
      expect(service.resendSeconds()).toBe(75);
      expect(service.phase()).toBe('code');
    });

    it('takes the wait of a 429 for the countdown and keeps the sign-in', () => {
      start();
      fail(resendNow(), 429, null, { 'Retry-After': '20', ...WAITING });

      expect(service.phase()).toBe('code');
      expect(service.resendSeconds()).toBe(20);
      expect(service.problem()?.key).toBe('telegram-sign-in.error.resend-wait');
    });

    it('keeps the sign-in and the code already sent when Telegram has no further delivery, and never asks again', () => {
      start();
      fail(resendNow(), 409, refused('NoFurtherDelivery'), WAITING);

      expect(service.phase()).toBe('code');
      expect(service.noFurtherDelivery()).toBe(true);
      expect(service.problem()?.key).toBe('telegram-sign-in.error.no-further-delivery');
      now += 600_000;
      service.resendCode();
      http.expectNone(RESEND_URL);
      service.submitCode(CODE);
      http.expectOne(CODE_URL).flush(CREATED, { ...CREATED_STATUS, headers: ENDED });
      expect(service.phase()).toBe('done');
    });

    it('goes to the password when the resend says the sign-in waits for it', () => {
      start();
      fail(resendNow(), 409, { title: 'Conflict', status: 409 }, WAITING);

      expect(service.phase()).toBe('password');
    });

    it('restarts without a cancel when the resend ended the sign-in (502)', () => {
      start();
      fail(resendNow(), 502, null, ENDED);

      expect(service.phase()).toBe('ready');
      expect(service.problem()?.key).toBe('telegram-sign-in.error.resend-ended');
      service.abandon();
      http.expectNone(CANCEL_URL);
    });

    it('stays without a countdown when the resend answer has no sign-in header', () => {
      start();
      fail(resendNow(), 502);

      expect(service.phase()).toBe('code');
      expect(service.problem()?.key).toBe('telegram-sign-in.error.resend-unclear');
    });
  });

  describe('the password', () => {
    const toPassword = (): void => {
      start();
      code().flush({ next: 'Password' }, { status: 202, statusText: 'Accepted', headers: WAITING });
    };

    it('sends the password and finishes', () => {
      toPassword();
      service.submitPassword(PASSWORD);

      const request = http.expectOne({ method: 'POST', url: PASSWORD_URL });
      expect(request.request.body).toEqual({ password: PASSWORD });
      request.flush(CREATED, { ...CREATED_STATUS, headers: ENDED });
      expect(service.phase()).toBe('done');
    });

    it('stays after a wrong password while the API waits, and restarts only when it says the sign-in ended', () => {
      toPassword();
      for (let attempt = 0; attempt < 3; attempt += 1) {
        service.submitPassword('wrong');
        fail(http.expectOne(PASSWORD_URL), 422, refused('PasswordInvalid'), WAITING);
        expect(service.phase()).toBe('password');
      }
      service.submitPassword('wrong');
      fail(http.expectOne(PASSWORD_URL), 422, refused('PasswordInvalid'), ENDED);

      expect(service.phase()).toBe('ready');
      expect(service.problem()?.key).toBe('telegram-sign-in.error.password-tries');
      service.abandon();
      http.expectNone(CANCEL_URL);
    });
  });

  describe('cancelling', () => {
    const ownService = (): { own: TelegramSignInService; end: () => void } => {
      const child = createEnvironmentInjector([TelegramSignInService], TestBed.inject(EnvironmentInjector));
      return { own: child.get(TelegramSignInService), end: () => child.destroy() };
    };
    const startOwn = (own: TelegramSignInService): void => {
      own.requestCode(NEW);
      http.expectOne({ method: 'POST', url: START_URL }).flush(STARTED);
    };

    it('cancels a waiting sign-in once, and the cancel survives the end of the service (the dialog)', () => {
      const { own, end } = ownService();
      startOwn(own);
      own.abandon();
      own.abandon();
      end();

      const requests = http.match({ method: 'POST', url: CANCEL_URL });
      expect(requests).toHaveLength(1);
      expect(requests[0].cancelled).toBe(false);
      requests[0].flush(null, NO_CONTENT);
    });

    it('cancels when the service ends while a sign-in waits', () => {
      const { own, end } = ownService();
      startOwn(own);
      end();

      const request = http.expectOne({ method: 'POST', url: CANCEL_URL });
      expect(request.cancelled).toBe(false);
      request.flush(null, NO_CONTENT);
    });

    it('cancels once on a restart while a sign-in waits, and not again when the service ends', () => {
      const { own, end } = ownService();
      startOwn(own);
      own.restart();
      end();

      const requests = http.match({ method: 'POST', url: CANCEL_URL });
      expect(requests).toHaveLength(1);
      expect(own.phase()).toBe('ready');
      expect(own.started()).toBeNull();
      requests[0].flush(null, NO_CONTENT);
    });

    it('cancels an unclear sign-in once on a restart, and not again when the service ends', () => {
      const { own, end } = ownService();
      startOwn(own);
      own.submitCode(CODE);
      http.expectOne(CODE_URL).error(new ProgressEvent('error'));
      expect(own.phase()).toBe('unclear');
      own.restart();
      end();

      const requests = http.match({ method: 'POST', url: CANCEL_URL });
      expect(requests).toHaveLength(1);
      requests[0].flush(null, NO_CONTENT);
    });

    it('cancels the waiting sign-in once before a new start, and the new one once when the service ends', () => {
      const { own, end } = ownService();
      startOwn(own);
      own.requestCode(RENEW);

      expect(http.match({ method: 'POST', url: CANCEL_URL })).toHaveLength(1);
      http.expectOne({ method: 'POST', url: RENEW_URL }).flush(STARTED);
      expect(own.phase()).toBe('code');
      end();
      expect(http.match({ method: 'POST', url: CANCEL_URL })).toHaveLength(1);
    });

    it('never cancels after the account was created or renewed', () => {
      start();
      code().flush(CREATED, { ...CREATED_STATUS, headers: ENDED });
      service.abandon();

      http.expectNone(CANCEL_URL);
    });

    it('ignores a failed cancel', () => {
      start();
      service.abandon();

      expect(() => fail(http.expectOne(CANCEL_URL), 404)).not.toThrow();
    });
  });

  describe('expiry', () => {
    it('cancels and says "expired" when the time runs out while no request is open', () => {
      start();
      now = Date.parse('2026-11-28T10:10:00Z');
      wait.elapse();

      http.expectOne({ method: 'POST', url: CANCEL_URL }).flush(null, NO_CONTENT);
      expect(service.phase()).toBe('ready');
      expect(service.problem()?.key).toBe('telegram-sign-in.error.expired');
    });

    it('waits for the answer of an open request instead (the 410 of the API is the authority)', () => {
      start();
      const request = code();
      now = Date.parse('2026-11-28T10:10:00Z');
      wait.elapse();

      http.expectNone(CANCEL_URL);
      fail(request, 410, null, ENDED);
      expect(service.problem()?.key).toBe('telegram-sign-in.error.expired');
      http.expectNone(CANCEL_URL);
    });
  });

  it('drops a request that was stopped, and nothing changes', () => {
    service.requestCode(NEW);
    const request = http.expectOne(START_URL);
    service.stop();

    expect(request.cancelled).toBe(true);
    expect(service.phase()).toBe('ready');
    expect(service.started()).toBeNull();
    expect(service.requestOpen()).toBe(false);
  });
});
