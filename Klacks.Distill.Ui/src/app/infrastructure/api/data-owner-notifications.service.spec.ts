// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { distillRequestInterceptor } from '../http/distill-request.interceptor';
import { DataOwnerNotificationsService } from './data-owner-notifications.service';

describe('DataOwnerNotificationsService', () => {
  let api: DataOwnerNotificationsService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(withInterceptors([distillRequestInterceptor])), provideHttpClientTesting()] });
    api = TestBed.inject(DataOwnerNotificationsService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('reads the settings and the open situations with a GET', () => {
    api.settings().subscribe();
    api.open().subscribe();

    const settings = http.expectOne('/api/owner-notifications/settings');
    const open = http.expectOne('/api/owner-notifications/open');
    expect([settings.request.method, open.request.method]).toEqual(['GET', 'GET']);
    settings.flush({});
    open.flush({});
  });

  it('changes the message language alone with a PUT of the JSON body and the guard header', () => {
    api.updateLanguage({ language: 'it' }).subscribe();

    const request = http.expectOne('/api/owner-notifications/language');
    request.flush(null, { status: 204, statusText: 'No Content' });

    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toEqual({ language: 'it' });
    expect(request.request.headers.get('X-Distill-Request')).toBe('1');
  });

  it('saves the settings with a PUT of the JSON body and the guard header, the token inside the body only', () => {
    api.updateSettings({ telegramEnabled: true, language: 'de', linkBaseUrl: null, botToken: null }).subscribe();

    const request = http.expectOne('/api/owner-notifications/settings');
    request.flush(null, { status: 204, statusText: 'No Content' });

    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toEqual({ telegramEnabled: true, language: 'de', linkBaseUrl: null, botToken: null });
    expect(request.request.headers.get('X-Distill-Request')).toBe('1');
    expect(request.request.url).not.toContain('token');
  });

  it('starts, looks, confirms, cancels and removes the recipient without sending a chat or a code', () => {
    api.startPairing().subscribe();
    api.checkPairing().subscribe();
    api.confirmPairing().subscribe();
    api.cancelPairing().subscribe();
    api.removeRecipient().subscribe();

    const calls = [
      ['POST', '/api/owner-notifications/pairing'],
      ['POST', '/api/owner-notifications/pairing/check'],
      ['POST', '/api/owner-notifications/pairing/confirm'],
      ['DELETE', '/api/owner-notifications/pairing'],
      ['DELETE', '/api/owner-notifications/recipient'],
    ];
    for (const [method, url] of calls) {
      const request = http.expectOne((candidate) => candidate.method === method && candidate.url === url);
      expect(request.request.body).toBeNull();
      expect(request.request.headers.get('X-Distill-Request')).toBe('1');
      request.flush(null, { status: 204, statusText: 'No Content' });
    }
  });

  it('sends the test message with a POST and no body', () => {
    api.sendTest().subscribe();

    const request = http.expectOne('/api/owner-notifications/test');
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toBeNull();
    request.flush({ outcome: 'Delivered' });
  });
});
