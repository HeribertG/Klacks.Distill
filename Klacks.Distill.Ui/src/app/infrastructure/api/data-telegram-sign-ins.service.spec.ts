// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpResponse, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { DataTelegramSignInsService } from './data-telegram-sign-ins.service';

const HASH = '0123456789abcdef0123456789abcdef';
const PHONE = '+41791234567';
const CODE = '12345';
const PASSWORD = 'two step secret';
const STARTED = { signInId: 's-1', codeDelivery: 'App', expiresUtc: '2026-11-28T10:10:00Z', resendAfterSeconds: 60 };
const COMPLETED = { accountId: 'a-1', renewed: true, displayName: 'Telegram' };

describe('DataTelegramSignInsService', () => {
  let service: DataTelegramSignInsService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(DataTelegramSignInsService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('starts with POST /api/telegram-sign-ins, exactly the four fields, and hands over the whole answer', () => {
    let answer: HttpResponse<unknown> | undefined;
    service.start({ displayName: '', apiId: '2040', apiHash: HASH, phoneNumber: PHONE }).subscribe((value) => (answer = value));

    const request = http.expectOne({ method: 'POST', url: '/api/telegram-sign-ins' });
    expect(Object.keys(request.request.body as object).sort()).toEqual(['apiHash', 'apiId', 'displayName', 'phoneNumber']);
    request.flush(STARTED);

    expect(answer?.status).toBe(200);
    expect(answer?.body).toEqual(STARTED);
  });

  it('renews with POST /api/telegram-sign-ins/accounts/{id} and only the phone number', () => {
    service.renew('a/1', { phoneNumber: PHONE }).subscribe();

    const request = http.expectOne({ method: 'POST', url: '/api/telegram-sign-ins/accounts/a%2F1' });
    expect(request.request.body).toEqual({ phoneNumber: PHONE });
    request.flush(STARTED);
  });

  it('sends the code with POST …/{id}/code and hands over status and both headers', () => {
    let answer: HttpResponse<unknown> | undefined;
    service.submitCode('s-1', { code: CODE }).subscribe((value) => (answer = value));

    const request = http.expectOne({ method: 'POST', url: '/api/telegram-sign-ins/s-1/code' });
    expect(request.request.body).toEqual({ code: CODE });
    request.flush(COMPLETED, {
      status: 200,
      statusText: 'OK',
      headers: { 'X-Distill-Remote-Logout': 'failed', 'X-Distill-Sign-In': 'ended' },
    });

    expect(answer?.status).toBe(200);
    expect(answer?.headers.get('X-Distill-Remote-Logout')).toBe('failed');
    expect(answer?.headers.get('X-Distill-Sign-In')).toBe('ended');
  });

  it('asks for a new code with POST …/{id}/code/resend and no body, and hands over the 200 with its wait and header', () => {
    let answer: HttpResponse<unknown> | undefined;
    service.resendCode('s-1').subscribe((value) => (answer = value));

    const request = http.expectOne({ method: 'POST', url: '/api/telegram-sign-ins/s-1/code/resend' });
    expect(request.request.body).toBeNull();
    request.flush({ resendAfterSeconds: 75 }, { status: 200, statusText: 'OK', headers: { 'X-Distill-Sign-In': 'waiting' } });

    expect(answer?.status).toBe(200);
    expect(answer?.body).toEqual({ resendAfterSeconds: 75 });
    expect(answer?.headers.get('X-Distill-Sign-In')).toBe('waiting');
  });

  it('sends the password with POST …/{id}/password', () => {
    service.submitPassword('s-1', { password: PASSWORD }).subscribe();

    const request = http.expectOne({ method: 'POST', url: '/api/telegram-sign-ins/s-1/password' });
    expect(request.request.body).toEqual({ password: PASSWORD });
    request.flush(COMPLETED, { status: 201, statusText: 'Created' });
  });

  it('cancels with POST …/{id}/cancel and no body', () => {
    service.cancel('s-1').subscribe();

    const request = http.expectOne({ method: 'POST', url: '/api/telegram-sign-ins/s-1/cancel' });
    expect(request.request.body).toBeNull();
    request.flush(null, { status: 204, statusText: 'No Content' });
  });

  it('never puts a secret into the address of a request', () => {
    service.start({ displayName: 'x', apiId: '2040', apiHash: HASH, phoneNumber: PHONE }).subscribe();
    service.submitCode('s-1', { code: CODE }).subscribe();
    service.submitPassword('s-1', { password: PASSWORD }).subscribe();

    const requests = http.match(() => true);
    expect(requests).toHaveLength(3);
    for (const request of requests) {
      for (const secret of [HASH, PHONE, CODE, PASSWORD]) {
        expect(request.request.urlWithParams).not.toContain(secret);
      }
      request.flush(null);
    }
  });
});
