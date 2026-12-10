// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { DataSessionService } from './data-session.service';

describe('DataSessionService', () => {
  let service: DataSessionService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(DataSessionService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  const expectNoBearer = (request: TestRequest): void => {
    expect(request.request.headers.has('Authorization')).toBe(false);
    expect(request.request.withCredentials).toBe(false);
  };

  it('reads the session state with GET /api/session', () => {
    let state: string | undefined;
    service.getSession().subscribe((info) => (state = info.state));

    const request = http.expectOne({ method: 'GET', url: '/api/session' });
    expectNoBearer(request);
    request.flush({ state: 'SignedOut', passwordMinLength: 12, passwordMaxLength: 128 });

    expect(state).toBe('SignedOut');
  });

  it('sets up the owner with POST /api/session/setup and the password as body', () => {
    service.setup({ password: 'a long first password' }).subscribe();

    const request = http.expectOne({ method: 'POST', url: '/api/session/setup' });
    expect(request.request.body).toEqual({ password: 'a long first password' });
    expectNoBearer(request);
    request.flush(null, { status: 204, statusText: 'No Content' });
  });

  it('signs in with POST /api/session/login', () => {
    service.login({ password: 'correct horse battery' }).subscribe();

    const request = http.expectOne({ method: 'POST', url: '/api/session/login' });
    expect(request.request.body).toEqual({ password: 'correct horse battery' });
    expectNoBearer(request);
    request.flush(null, { status: 204, statusText: 'No Content' });
  });

  it('signs out with POST /api/session/logout without a body', () => {
    service.logout().subscribe();

    const request = http.expectOne({ method: 'POST', url: '/api/session/logout' });
    expect(request.request.body).toBeNull();
    expectNoBearer(request);
    request.flush(null, { status: 204, statusText: 'No Content' });
  });

  it('changes the password with POST /api/session/password', () => {
    service.changePassword({ currentPassword: 'old one', newPassword: 'a brand new password' }).subscribe();

    const request = http.expectOne({ method: 'POST', url: '/api/session/password' });
    expect(request.request.body).toEqual({ currentPassword: 'old one', newPassword: 'a brand new password' });
    expectNoBearer(request);
    request.flush(null, { status: 204, statusText: 'No Content' });
  });

  it('reads one page of the sign-in log with GET /api/session/events', () => {
    service.signInEvents(2, 10).subscribe();

    const request = http.expectOne((sent) => sent.method === 'GET' && sent.url === '/api/session/events');
    expect(request.request.params.get('page')).toBe('2');
    expect(request.request.params.get('pageSize')).toBe('10');
    expectNoBearer(request);
    request.flush({ items: [], totalCount: 0, page: 2, pageSize: 10 });
  });
  it('checks the setup code on its own route', () => {
    service.checkSetupCode('ABCD').subscribe();
    expect(http.expectOne({ method: 'POST', url: '/api/session/setup/code' }).request.body).toEqual({ setupCode: 'ABCD' });
  });
  it('uses the routes of the second factor', () => {
    service.startSetupAuthenticator('ABCD').subscribe();
    expect(http.expectOne({ method: 'POST', url: '/api/session/setup/authenticator' }).request.body).toEqual({ setupCode: 'ABCD' });
    service.stepUp({ password: 'p', totpCode: '1' }).subscribe();
    expect(http.expectOne({ method: 'POST', url: '/api/session/step-up' }).request.body).toEqual({ password: 'p', totpCode: '1' });
    service.secondFactor().subscribe();
    http.expectOne({ method: 'GET', url: '/api/session/second-factor' });
    service.startTotpEnrolment().subscribe();
    http.expectOne({ method: 'POST', url: '/api/session/totp/enrolment' });
    service.confirmTotp({ code: '1' }).subscribe();
    expect(http.expectOne({ method: 'POST', url: '/api/session/totp' }).request.body).toEqual({ code: '1' });
    service.disableTotp({ code: '2' }).subscribe();
    expect(http.expectOne({ method: 'POST', url: '/api/session/totp/disable' }).request.body).toEqual({ code: '2' });
    service.renewRecoveryCodes().subscribe();
    expect(http.expectOne({ method: 'POST', url: '/api/session/recovery-codes' }).request.body).toBeNull();
    service.renewRecoveryCodes('3').subscribe();
    expect(http.expectOne({ method: 'POST', url: '/api/session/recovery-codes' }).request.body).toEqual({ currentCode: '3' });
  });
});