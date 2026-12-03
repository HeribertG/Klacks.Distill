// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { createEnvironmentInjector, EnvironmentInjector } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { StartLinkRequest } from '../../domain/models/linked-devices/start-link-request.interface';
import { ManualWait } from '../../testing/manual-wait.testing';
import { CLOCK } from '../polling/clock.token';
import { REQUEST_TIME_LIMIT } from '../polling/request-time-limit.token';
import { WAIT } from '../polling/wait.token';
import { LinkedDeviceLinkService } from './linked-device-link.service';

type FlushBody = Parameters<TestRequest['flush']>[0];

const START_URL = '/api/linked-device-links';
const RELINK_URL = '/api/linked-device-links/accounts/acc-9';
const STATUS_URL = '/api/linked-device-links/l-1';
const CANCEL_URL = '/api/linked-device-links/l-1/cancel';
const NOW_MS = Date.parse('2026-12-03T10:00:00Z');
const STARTED = { linkId: 'l-1', expiresUtc: '2026-12-03T10:03:00Z' };
const REQUEST: StartLinkRequest = { network: 'WhatsApp', method: 'Qr', notBusinessConfirmed: true };
const QR = '2@secret-qr-string,abc,def';
const STEP = { phase: 'Step', display: 'Qr', data: QR, expiresUtc: '2026-12-03T10:00:20Z', accountId: null, renewed: false, reason: null };
const WAITING = { phase: 'Waiting', display: null, data: null, expiresUtc: null, accountId: null, renewed: false, reason: null };
const DONE = { phase: 'Done', display: null, data: null, expiresUtc: null, accountId: 'acc-1', renewed: false, reason: null };
const failed = (reason: string | null): FlushBody => ({ ...WAITING, phase: 'Failed', reason });

describe('LinkedDeviceLinkService', () => {
  let http: HttpTestingController;
  let wait: ManualWait;
  let limits: ManualWait;
  let now: number;
  let service: LinkedDeviceLinkService;

  beforeEach(() => {
    wait = new ManualWait();
    limits = new ManualWait();
    now = NOW_MS;
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        LinkedDeviceLinkService,
        { provide: WAIT, useValue: wait.wait },
        { provide: REQUEST_TIME_LIMIT, useValue: limits.wait },
        { provide: CLOCK, useValue: () => now },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    service = TestBed.inject(LinkedDeviceLinkService);
  });

  afterEach(() => http.verify());

  const start = (request: StartLinkRequest = REQUEST): void => {
    service.startNew(request);
    http.expectOne({ method: 'POST', url: START_URL }).flush(STARTED);
  };
  const second = (): void => {
    now += 1000;
    wait.elapse();
  };
  const seconds = (count: number): void => {
    for (let index = 0; index < count; index += 1) second();
  };
  const status = (): TestRequest => http.expectOne({ method: 'GET', url: STATUS_URL });
  const fail = (request: TestRequest, code: number): void => request.flush(null, { status: code, statusText: 'failure' });

  describe('the start', () => {
    it('sends the form, then asks for the state at once and shows the full time of the network', () => {
      service.startNew(REQUEST);
      const sent = http.expectOne({ method: 'POST', url: START_URL });

      expect(sent.request.body).toEqual(REQUEST);
      expect(service.phase()).toBe('starting');
      expect(service.requestOpen()).toBe(true);

      sent.flush(STARTED);

      expect(service.phase()).toBe('waiting');
      expect(service.remainingSeconds()).toBe(180);
      status().flush(WAITING);
      expect(service.requestOpen()).toBe(false);
    });

    it('counts 130 seconds for Signal', () => {
      start({ network: 'Signal', method: 'Qr', notBusinessConfirmed: false });
      status().flush(WAITING);

      expect(service.remainingSeconds()).toBe(130);
    });

    it('sends a re-link to the route of the account', () => {
      service.startRelink('acc-9', 'WhatsApp', { method: 'Code', phone: '+41791234567' });
      const sent = http.expectOne({ method: 'POST', url: RELINK_URL });

      expect(sent.request.body).toEqual({ method: 'Code', phone: '+41791234567' });
      sent.flush(STARTED);
      status().flush(WAITING);
      expect(service.phase()).toBe('waiting');
    });

    it.each([
      [429, { kind: 'LinkPending' }, 'linked-device.error.link-pending'],
      [409, { kind: 'HelperRejected', reason: 'HashMismatch' }, 'linked-device.error.helper-rejected'],
      [409, { kind: 'HelperMissing', reason: 'FileMissing' }, 'linked-device.error.helper-missing'],
      [400, null, 'linked-device.error.invalid'],
      [413, null, 'linked-device.error.invalid'],
      [500, null, 'errors.generic'],
    ])('goes back to the form with a text for a refused start (%s)', (code, body, key) => {
      service.startNew(REQUEST);
      http.expectOne({ method: 'POST', url: START_URL }).flush(body, { status: code, statusText: 'refused' });

      expect(service.phase()).toBe('idle');
      expect(service.refusalKey()).toBe(key);
      expect(service.requestOpen()).toBe(false);
    });

    it('names a gone account and a still linked one for a re-link', () => {
      service.startRelink('acc-9', 'WhatsApp', { method: 'Qr' });
      http.expectOne({ method: 'POST', url: RELINK_URL }).flush(null, { status: 404, statusText: 'gone' });
      expect(service.refusalKey()).toBe('mailboxes.error.gone');

      service.startRelink('acc-9', 'WhatsApp', { method: 'Qr' });
      http.expectOne({ method: 'POST', url: RELINK_URL }).flush({ kind: 'StillLinked' }, { status: 409, statusText: 'conflict' });
      expect(service.refusalKey()).toBe('linked-device.error.still-linked');
    });

    it('ends without a text on a 401', () => {
      service.startNew(REQUEST);
      http.expectOne({ method: 'POST', url: START_URL }).flush(null, { status: 401, statusText: 'unauthorised' });

      expect(service.phase()).toBe('failed');
      expect(service.messageKey()).toBeNull();
    });

    it('refuses an answer without a link id', () => {
      service.startNew(REQUEST);
      http.expectOne({ method: 'POST', url: START_URL }).flush({ expiresUtc: STARTED.expiresUtc });

      expect(service.phase()).toBe('idle');
      expect(service.refusalKey()).toBe('linked-device.error.start-invalid');
    });

    it('gives up a start that gets no answer within its time, like one that did not arrive, so the form is free again', () => {
      service.startNew(REQUEST);
      const sent = http.expectOne({ method: 'POST', url: START_URL });
      expect(limits.requested).toEqual([30_000]);

      limits.elapse();

      expect(sent.cancelled).toBe(true);
      expect(service.phase()).toBe('idle');
      expect(service.requestOpen()).toBe(false);
      const timedOutKey = service.refusalKey();
      service.startNew(REQUEST);
      http.expectOne({ method: 'POST', url: START_URL }).error(new ProgressEvent('error'));
      expect(timedOutKey).not.toBeNull();
      expect(service.refusalKey()).toBe(timedOutKey);
    });

    it('sends no second start while one is open', () => {
      service.startNew(REQUEST);
      service.startNew(REQUEST);

      http.expectOne({ method: 'POST', url: START_URL }).flush(STARTED);
      status().flush(WAITING);
    });
  });

  describe('asking for the state', () => {
    it('asks every two seconds, one question at a time, and counts the time down', () => {
      start();
      const first = status();
      second();
      http.expectNone(STATUS_URL);
      first.flush(WAITING);
      second();
      http.expectNone(STATUS_URL);
      second();
      status().flush(WAITING);

      expect(service.remainingSeconds()).toBe(177);
    });

    it('hands on the QR string only in the step and clears it on the next Waiting', () => {
      start();
      status().flush(STEP);

      expect(service.phase()).toBe('step');
      expect(service.step()).toEqual({ display: 'Qr', data: QR });

      seconds(2);
      status().flush(WAITING);

      expect(service.phase()).toBe('waiting');
      expect(service.step()).toBeNull();
    });

    it('shows nothing to scan for a step without usable data', () => {
      start();
      status().flush({ ...STEP, data: '' });

      expect(service.phase()).toBe('waiting');
      expect(service.step()).toBeNull();
    });

    it('ends with the account on Done and asks nothing more', () => {
      start();
      status().flush(STEP);
      seconds(2);
      status().flush({ ...DONE, renewed: true });

      expect(service.phase()).toBe('done');
      expect(service.completion()).toEqual({ accountId: 'acc-1', renewed: true });
      expect(service.step()).toBeNull();
      expect(wait.pendingCount).toBe(0);
    });

    it.each([
      ['Expired', 'linked-device.failure.expired'],
      ['Cancelled', 'linked-device.failure.cancelled'],
      ['BusinessAccount', 'linked-device.failure.business-account'],
      ['AlreadyLinked', 'linked-device.failure.already-linked'],
      ['NetworkRefused', 'linked-device.failure.network-refused'],
      ['Outdated', 'linked-device.failure.outdated'],
      ['HelperFailed', 'linked-device.failure.helper-failed'],
      ['WrongAccount', 'linked-device.failure.wrong-account'],
      ['SomethingNew', 'linked-device.failure.unknown'],
    ])('ends on Failed with the text of the reason %s', (reason, key) => {
      start();
      status().flush(STEP);
      seconds(2);
      status().flush(failed(reason));

      expect(service.phase()).toBe('failed');
      expect(service.messageKey()).toBe(key);
      expect(service.step()).toBeNull();
    });

    it('ends with the general text and gives the link back for a phase it does not know', () => {
      start();
      status().flush({ ...WAITING, phase: 'Surprise' });

      http.expectOne({ method: 'POST', url: CANCEL_URL }).flush(null, { status: 204, statusText: 'No Content' });
      expect(service.messageKey()).toBe('linked-device.failure.unknown');
    });

    it('ends as gone on a 404 and silently on a 401', () => {
      start();
      fail(status(), 404);
      expect(service.messageKey()).toBe('linked-device.failure.gone');

      start();
      fail(status(), 401);
      expect(service.phase()).toBe('failed');
      expect(service.messageKey()).toBeNull();
    });

    it('stops after three passing failures in a row, clears the step and asks again after retry', () => {
      start();
      status().flush(STEP);
      seconds(2);
      fail(status(), 503);
      seconds(2);
      fail(status(), 503);
      expect(service.failures()).toBe(2);
      expect(service.step()).toEqual({ display: 'Qr', data: QR });
      seconds(2);
      fail(status(), 503);

      expect(service.phase()).toBe('connection-problem');
      expect(service.messageKey()).toBe('linked-device.status.server-error');
      expect(service.step()).toBeNull();
      seconds(2);
      http.expectNone(STATUS_URL);

      service.retryAfterConnectionProblem();
      second();
      status().flush(WAITING);
      expect(service.phase()).toBe('waiting');
      expect(service.messageKey()).toBeNull();
    });

    it('says Distill is not reachable when the requests do not arrive', () => {
      start();
      status().error(new ProgressEvent('error'));
      seconds(2);
      status().error(new ProgressEvent('error'));
      seconds(2);
      status().error(new ProgressEvent('error'));

      expect(service.messageKey()).toBe('linked-device.status.connection-lost');
    });

    it('ends as expired after the time plus one poll interval and gives the link back', () => {
      start({ network: 'Signal', method: 'Qr', notBusinessConfirmed: false });
      status().flush(STEP);
      for (let elapsed = 0; elapsed < 130; elapsed += 2) {
        seconds(2);
        status().flush(STEP);
      }
      seconds(2);

      http.expectOne({ method: 'POST', url: CANCEL_URL }).flush(null, { status: 204, statusText: 'No Content' });
      expect(service.phase()).toBe('failed');
      expect(service.messageKey()).toBe('linked-device.failure.expired');
      expect(service.remainingSeconds()).toBe(0);
      expect(service.step()).toBeNull();
    });
  });

  describe('cancel', () => {
    it('stops asking at once, clears the step and stays busy until the API answered', () => {
      start();
      status().flush(STEP);

      service.cancel();

      expect(service.phase()).toBe('cancelling');
      expect(service.step()).toBeNull();
      const cancel = http.expectOne({ method: 'POST', url: CANCEL_URL });
      expect(wait.pendingCount).toBe(0);
      http.expectNone(STATUS_URL);
      expect(service.phase()).toBe('cancelling');

      cancel.flush(null, { status: 204, statusText: 'No Content' });
      expect(service.phase()).toBe('idle');
    });

    it('goes back to idle also when the cancel fails or the link is already gone', () => {
      start();
      status().flush(WAITING);
      service.cancel();
      http.expectOne({ method: 'POST', url: CANCEL_URL }).flush(null, { status: 404, statusText: 'gone' });

      expect(service.phase()).toBe('idle');
    });

    it('is never stuck in cancelling: a cancel without an answer within 10 s plus a buffer ends as idle', () => {
      start();
      status().flush(WAITING);
      service.cancel();
      const cancel = http.expectOne({ method: 'POST', url: CANCEL_URL });
      expect(limits.requested.at(-1)).toBe(15_000);
      expect(service.phase()).toBe('cancelling');

      limits.elapse();

      expect(cancel.cancelled).toBe(true);
      expect(service.phase()).toBe('idle');
    });

    it('says whether a link is pending', () => {
      expect(service.pending()).toBe(false);
      start();
      expect(service.pending()).toBe(true);
      status().flush(DONE);
      expect(service.pending()).toBe(false);
    });

    it('sends nothing when no link runs', () => {
      service.cancel();

      http.expectNone(CANCEL_URL);
      expect(service.phase()).toBe('idle');
    });

    it('gives the link back when the service ends while it runs, and clears the step', () => {
      const child = createEnvironmentInjector([LinkedDeviceLinkService], TestBed.inject(EnvironmentInjector));
      const own = child.get(LinkedDeviceLinkService);
      own.startNew(REQUEST);
      http.expectOne({ method: 'POST', url: START_URL }).flush(STARTED);
      status().flush(STEP);
      expect(own.step()).not.toBeNull();

      child.destroy();

      expect(own.step()).toBeNull();
      http.expectOne({ method: 'POST', url: CANCEL_URL }).flush(null, { status: 204, statusText: 'No Content' });
    });

    it('sends no cancel when the service ends after the link was done', () => {
      const child = createEnvironmentInjector([LinkedDeviceLinkService], TestBed.inject(EnvironmentInjector));
      const own = child.get(LinkedDeviceLinkService);
      own.startNew(REQUEST);
      http.expectOne({ method: 'POST', url: START_URL }).flush(STARTED);
      status().flush(DONE);

      child.destroy();

      http.expectNone(CANCEL_URL);
    });
  });
});
