// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ManualWait } from '../../testing/manual-wait.testing';
import { CLOCK } from '../polling/clock.token';
import { WAIT } from '../polling/wait.token';
import { OwnerNotificationOverviewService } from './owner-notification-overview.service';
import { OwnerNotificationPairingService } from './owner-notification-pairing.service';
import { OwnerNotificationSettingsPageService } from './owner-notification-settings-page.service';

const BASE = '/api/owner-notifications';
const NOW = Date.UTC(2026, 11, 3, 12, 0, 0);
const START = { deepLink: 'https://t.me/my_distill_bot?start=AbC123', expiresUtc: '2026-12-03T12:10:00Z' };

describe('OwnerNotificationPairingService', () => {
  let http: HttpTestingController;
  let wait: ManualWait;
  let now: number;
  let service: OwnerNotificationPairingService;

  const answerCheck = (body: object | null, status = 200): void => {
    http.expectOne(`${BASE}/pairing/check`).flush(body, { status, statusText: 'x' });
  };

  const waiting = (): void => {
    service.start();
    http.expectOne({ method: 'POST', url: `${BASE}/pairing` }).flush(START);
  };

  beforeEach(() => {
    wait = new ManualWait();
    now = NOW;
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        OwnerNotificationPairingService,
        OwnerNotificationSettingsPageService,
        { provide: WAIT, useValue: wait.wait },
        { provide: CLOCK, useValue: () => now },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    service = TestBed.inject(OwnerNotificationPairingService);
  });

  afterEach(() => {
    http.verify({ ignoreCancelled: true });
    TestBed.inject(OwnerNotificationOverviewService);
  });

  it('starts waiting with the checked link and the minutes left, and asks first after three seconds', () => {
    waiting();

    expect(service.phase()).toBe('waiting');
    expect(service.deepLink()).toBe(START.deepLink);
    expect(service.minutesLeft()).toBe(10);
    expect(wait.requested).toEqual([3000]);
    http.expectNone(`${BASE}/pairing/check`);
  });

  it('refuses a link that is not the link to a bot and cancels the pairing on the server', () => {
    service.start();
    http.expectOne({ method: 'POST', url: `${BASE}/pairing` }).flush({ deepLink: 'https://evil.example/x?start=a', expiresUtc: START.expiresUtc });

    expect(service.phase()).toBe('idle');
    expect(service.deepLink()).toBeNull();
    expect(service.errorKey()).toBe('notifications.error.pairing-failed');
    http.expectOne({ method: 'DELETE', url: `${BASE}/pairing` }).flush(null, { status: 204, statusText: 'No Content' });
  });

  it('says that a bot is needed first when the API answers 409 NoBot', () => {
    service.start();
    http.expectOne({ method: 'POST', url: `${BASE}/pairing` }).flush({ code: 'NoBot' }, { status: 409, statusText: 'Conflict' });

    expect(service.phase()).toBe('idle');
    expect(service.errorKey()).toBe('notifications.error.no-bot');
  });

  it('polls every three seconds while waiting and counts the minutes down', () => {
    waiting();
    now = NOW + 4 * 60 * 1000 + 1;

    wait.elapse();
    answerCheck({ state: 'Waiting', receivedUtc: null, chatIdEnding: null });

    expect(service.minutesLeft()).toBe(6);
    expect(wait.requested).toEqual([3000, 3000]);
    expect(service.phase()).toBe('waiting');
  });

  it('stops at received, keeps only the time and the last digits and hides the link', () => {
    waiting();

    wait.elapse();
    answerCheck({ state: 'Received', receivedUtc: '2026-12-03T12:03:00Z', chatIdEnding: '4711' });

    expect(service.phase()).toBe('received');
    expect(service.received()).toEqual({ receivedUtc: '2026-12-03T12:03:00Z', chatIdEnding: '4711' });
    expect(service.deepLink()).toBeNull();
    expect(wait.pendingCount).toBe(0);
  });

  it('stops at expired when the API says so', () => {
    waiting();

    wait.elapse();
    answerCheck({ state: 'Expired', receivedUtc: null, chatIdEnding: null });

    expect(service.phase()).toBe('expired');
    expect(service.deepLink()).toBeNull();
    expect(wait.pendingCount).toBe(0);
  });

  it('stops without asking again when the time ran out here', () => {
    waiting();
    now = NOW + 10 * 60 * 1000;

    wait.elapse();

    http.expectNone(`${BASE}/pairing/check`);
    expect(service.phase()).toBe('expired');
  });

  it('goes on after "busy" and counts no failure', () => {
    waiting();

    wait.elapse();
    answerCheck({ code: 'PairingBusy' }, 409);
    wait.elapse();
    answerCheck({ state: 'Waiting', receivedUtc: null, chatIdEnding: null });

    expect(service.phase()).toBe('waiting');
    expect(service.errorKey()).toBeNull();
    expect(wait.pendingCount).toBe(1);
  });

  it('gives up after three failed looks in a row', () => {
    waiting();

    for (let failure = 0; failure < 3; failure += 1) {
      wait.elapse();
      answerCheck(null, 500);
    }

    expect(service.phase()).toBe('idle');
    expect(service.errorKey()).toBe('notifications.error.pairing-failed');
    expect(wait.pendingCount).toBe(0);
  });

  it('forgets earlier failures after a good look', () => {
    waiting();

    wait.elapse();
    answerCheck(null, 500);
    wait.elapse();
    answerCheck(null, 500);
    wait.elapse();
    answerCheck({ state: 'Waiting', receivedUtc: null, chatIdEnding: null });
    wait.elapse();
    answerCheck(null, 500);

    expect(service.phase()).toBe('waiting');
    expect(wait.pendingCount).toBe(1);
  });

  it('stops quietly when the session ended', () => {
    waiting();

    wait.elapse();
    answerCheck(null, 401);

    expect(wait.pendingCount).toBe(0);
    expect(service.errorKey()).toBeNull();
  });

  it('stops polling with the page', () => {
    waiting();

    TestBed.resetTestingModule();

    expect(wait.pendingCount).toBe(0);
  });

  it('cancels: stops polling, forgets the link and tells the API', () => {
    waiting();

    service.cancel();

    expect(service.phase()).toBe('idle');
    expect(service.deepLink()).toBeNull();
    expect(wait.pendingCount).toBe(0);
    http.expectOne({ method: 'DELETE', url: `${BASE}/pairing` }).flush(null, { status: 204, statusText: 'No Content' });
  });

  it('confirms without sending any value and reloads the settings and the overview', () => {
    waiting();
    wait.elapse();
    answerCheck({ state: 'Received', receivedUtc: '2026-12-03T12:03:00Z', chatIdEnding: '4711' });
    let result: unknown = null;

    service.confirm().subscribe((value) => (result = value));
    const request = http.expectOne({ method: 'POST', url: `${BASE}/pairing/confirm` });
    expect(request.request.body).toBeNull();
    request.flush(null, { status: 204, statusText: 'No Content' });

    expect(result).toEqual({ errorKey: null, sessionEnded: false });
    expect(service.phase()).toBe('idle');
    expect(service.received()).toBeNull();
    http.expectOne({ method: 'GET', url: `${BASE}/settings` }).flush({});
  });

  it('answers with the "nothing received" text when the API has no chat to confirm, and starts over', () => {
    waiting();
    let result: { errorKey: string | null } | null = null;

    service.confirm().subscribe((value) => (result = value));
    http.expectOne({ method: 'POST', url: `${BASE}/pairing/confirm` }).flush({ code: 'NothingReceived' }, { status: 409, statusText: 'Conflict' });

    expect(result).toEqual({ errorKey: 'notifications.error.nothing-received', sessionEnded: false });
    expect(service.phase()).toBe('idle');
    expect(wait.pendingCount).toBe(0);
  });
});
