// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { OwnerNotificationTestResult } from '../../domain/models/owner-notifications/owner-notification-test-result.interface';
import { ManualWait } from '../../testing/manual-wait.testing';
import { WAIT } from '../polling/wait.token';
import { WriteResult } from '../shared/write-result.interface';
import { OwnerNotificationOverviewService } from './owner-notification-overview.service';
import { OwnerNotificationSettingsPageService } from './owner-notification-settings-page.service';

const BASE = '/api/owner-notifications';
const REQUEST = { telegramEnabled: true, language: 'de', linkBaseUrl: null, botToken: null };

describe('OwnerNotificationSettingsPageService', () => {
  let http: HttpTestingController;
  let service: OwnerNotificationSettingsPageService;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), OwnerNotificationSettingsPageService, { provide: WAIT, useValue: new ManualWait().wait }],
    });
    http = TestBed.inject(HttpTestingController);
    service = TestBed.inject(OwnerNotificationSettingsPageService);
  });

  afterEach(() => http.verify({ ignoreCancelled: true }));

  it('loads the settings and gives an error key for a failed load', () => {
    service.load();
    http.expectOne(`${BASE}/settings`).flush({ hasBotToken: true });
    expect(service.settings()?.hasBotToken).toBe(true);

    service.load();
    http.expectOne(`${BASE}/settings`).flush(null, { status: 500, statusText: 'Server Error' });
    expect(service.settingsErrorKey()).toBe('errors.generic');
    expect(service.settings()?.hasBotToken).toBe(true);
  });

  it('reloads the settings and the bell after a save that worked', () => {
    TestBed.inject(OwnerNotificationOverviewService).start();
    http.expectOne(`${BASE}/open`).flush({ groups: [] });
    let result: WriteResult | null = null;

    service.save(REQUEST).subscribe((value) => (result = value));
    http.expectOne({ method: 'PUT', url: `${BASE}/settings` }).flush(null, { status: 204, statusText: 'No Content' });

    expect(result).toEqual({ errorKey: null, sessionEnded: false });
    http.expectOne({ method: 'GET', url: `${BASE}/settings` }).flush({});
    http.expectOne({ method: 'GET', url: `${BASE}/open` }).flush({ groups: [] });
  });

  it('reloads nothing after a refused save and gives the key of the refused field', () => {
    let result: WriteResult | null = null;

    service.save({ ...REQUEST, botToken: 'x' }).subscribe((value) => (result = value));
    http.expectOne({ method: 'PUT', url: `${BASE}/settings` }).flush({ errors: { BotToken: ['x'] } }, { status: 400, statusText: 'Bad Request' });

    expect(result).toEqual({ errorKey: 'notifications.error.token', sessionEnded: false });
    http.expectNone(`${BASE}/settings`);
  });

  it('tells that the session ended on a 401', () => {
    let result: WriteResult | null = null;

    service.save(REQUEST).subscribe((value) => (result = value));
    http.expectOne({ method: 'PUT', url: `${BASE}/settings` }).flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(result).toEqual({ errorKey: null, sessionEnded: true });
  });

  it('removes the recipient with a DELETE and reloads', () => {
    let result: WriteResult | null = null;

    service.removeRecipient().subscribe((value) => (result = value));
    http.expectOne({ method: 'DELETE', url: `${BASE}/recipient` }).flush(null, { status: 204, statusText: 'No Content' });

    expect(result).toEqual({ errorKey: null, sessionEnded: false });
    http.expectOne({ method: 'GET', url: `${BASE}/settings` }).flush({});
  });

  it('turns the outcome of a test message into its text and reloads the state of the channel', () => {
    let result: OwnerNotificationTestResult | null = null;

    service.sendTest().subscribe((value) => (result = value));
    http.expectOne({ method: 'POST', url: `${BASE}/test` }).flush({ outcome: 'TokenRejected' });

    expect(result).toEqual({ textKey: 'notifications.test.token-rejected', seconds: null, delivered: false, sessionEnded: false });
    http.expectOne({ method: 'GET', url: `${BASE}/settings` }).flush({});
  });

  it('marks a delivered test message', () => {
    let result: OwnerNotificationTestResult | null = null;

    service.sendTest().subscribe((value) => (result = value));
    http.expectOne({ method: 'POST', url: `${BASE}/test` }).flush({ outcome: 'Delivered' });

    expect(result).toMatchObject({ delivered: true, textKey: 'notifications.test.delivered' });
    http.expectOne({ method: 'GET', url: `${BASE}/settings` }).flush({});
  });

  it('names the seconds of a cooldown from Retry-After and the missing readiness', () => {
    let result: OwnerNotificationTestResult | null = null;

    service.sendTest().subscribe((value) => (result = value));
    http
      .expectOne({ method: 'POST', url: `${BASE}/test` })
      .flush({ code: 'Cooldown' }, { status: 429, statusText: 'Too Many Requests', headers: { 'Retry-After': '42' } });
    expect(result).toEqual({ textKey: 'notifications.error.cooldown', seconds: 42, delivered: false, sessionEnded: false });

    service.sendTest().subscribe((value) => (result = value));
    http.expectOne({ method: 'POST', url: `${BASE}/test` }).flush({ code: 'NotReady' }, { status: 409, statusText: 'Conflict' });
    expect(result).toMatchObject({ textKey: 'notifications.error.not-ready', seconds: null });
  });
});
