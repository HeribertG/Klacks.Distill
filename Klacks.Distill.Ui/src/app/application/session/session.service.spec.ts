// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { SessionService } from './session.service';

describe('SessionService', () => {
  let session: SessionService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    session = TestBed.inject(SessionService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  const noContent = { status: 204, statusText: 'No Content' };

  it('takes state and password rules from GET /api/session and returns the state', () => {
    let result: string | null | undefined;
    session.refresh().subscribe((state) => (result = state));

    http.expectOne('/api/session').flush({ state: 'SetupRequired', passwordMinLength: 14, passwordMaxLength: 100 });

    expect(result).toBe('SetupRequired');
    expect(session.state()).toBe('SetupRequired');
    expect(session.passwordMinLength()).toBe(14);
    expect(session.passwordMaxLength()).toBe(100);
    expect(session.checkFailed()).toBe(false);
  });

  it('reports a failed state request as checkFailed and null without throwing, and clears it on the next answer', () => {
    const results: (string | null)[] = [];
    const errors: unknown[] = [];
    session.refresh().subscribe({ next: (state) => results.push(state), error: (error: unknown) => errors.push(error) });
    http.expectOne('/api/session').error(new ProgressEvent('error'), { status: 0, statusText: '' });

    expect(results).toEqual([null]);
    expect(errors).toEqual([]);
    expect(session.checkFailed()).toBe(true);

    session.refresh().subscribe((state) => results.push(state));
    http.expectOne('/api/session').flush({ state: 'SignedOut', passwordMinLength: 12, passwordMaxLength: 128 });

    expect(results).toEqual([null, 'SignedOut']);
    expect(session.checkFailed()).toBe(false);
  });

  it('treats a server error of the state request like an unreachable API', () => {
    let result: string | null | undefined;
    session.refresh().subscribe((state) => (result = state));
    http.expectOne('/api/session').flush(null, { status: 500, statusText: 'Server Error' });

    expect(result).toBeNull();
    expect(session.checkFailed()).toBe(true);
  });

  it('marks the session signed in after a successful setup or sign-in only', () => {
    session.state.set('SignedOut');
    session.login('wrong one').subscribe({ error: () => undefined });
    http.expectOne('/api/session/login').flush(null, { status: 401, statusText: 'Unauthorized' });
    expect(session.state()).toBe('SignedOut');

    session.login('correct horse battery').subscribe();
    http.expectOne('/api/session/login').flush(null, noContent);
    expect(session.state()).toBe('SignedIn');

    session.state.set('SetupRequired');
    session.setup('a long first password').subscribe();
    const setup = http.expectOne('/api/session/setup');
    expect(setup.request.body).toEqual({ password: 'a long first password' });
    setup.flush(null, noContent);
    expect(session.state()).toBe('SignedIn');
  });

  it('passes the password change through without changing the state', () => {
    session.state.set('SignedIn');
    session.changePassword({ currentPassword: 'old one', newPassword: 'a brand new password' }).subscribe();

    const request = http.expectOne('/api/session/password');
    expect(request.request.body).toEqual({ currentPassword: 'old one', newPassword: 'a brand new password' });
    request.flush(null, noContent);
    expect(session.state()).toBe('SignedIn');
  });

  it('marks the session signed out after a successful sign-out', () => {
    session.state.set('SignedIn');
    session.logout().subscribe();

    http.expectOne({ method: 'POST', url: '/api/session/logout' }).flush(null, noContent);

    expect(session.state()).toBe('SignedOut');
  });

  it('keeps the state after a failed sign-out, because the session on the server may still be alive', () => {
    session.state.set('SignedIn');
    const errors: unknown[] = [];
    session.logout().subscribe({ error: (error: unknown) => errors.push(error) });

    http.expectOne('/api/session/logout').error(new ProgressEvent('error'), { status: 0, statusText: '' });

    expect(errors.length).toBe(1);
    expect(session.state()).toBe('SignedIn');
  });

  it('marks the session signed out on request', () => {
    session.state.set('SignedIn');
    session.markSignedOut();
    expect(session.state()).toBe('SignedOut');
  });
});
