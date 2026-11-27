// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router, Routes } from '@angular/router';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { Subject } from 'rxjs';
import { SessionState } from '../../domain/models/session/session-state.type';
import { sessionExpiredInterceptor } from './session-expired.interceptor';
import { SessionService } from './session.service';

describe('sessionExpiredInterceptor', () => {
  let client: HttpClient;
  let http: HttpTestingController;
  let router: Router;
  let state: ReturnType<typeof signal<SessionState | null>>;
  let markSignedOut: ReturnType<typeof vi.fn>;
  let dismissAll: ReturnType<typeof vi.fn>;
  let navigate: ReturnType<typeof vi.spyOn>;

  const setUp = (currentUrl: string | null, routes: Routes = []): void => {
    state = signal<SessionState | null>('SignedIn');
    markSignedOut = vi.fn(() => state.set('SignedOut'));
    dismissAll = vi.fn();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([sessionExpiredInterceptor])),
        provideHttpClientTesting(),
        provideRouter(routes),
        { provide: SessionService, useValue: { markSignedOut, state } },
        { provide: NgbModal, useValue: { dismissAll } },
      ],
    });
    client = TestBed.inject(HttpClient);
    http = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
    if (currentUrl !== null) vi.spyOn(router, 'url', 'get').mockReturnValue(currentUrl);
    navigate = vi.spyOn(router, 'navigate').mockResolvedValue(true);
  };

  afterEach(() => {
    http.verify();
    vi.restoreAllMocks();
    TestBed.resetTestingModule();
  });

  const send = (method: 'GET' | 'POST', url: string, status: number): unknown[] => {
    const errors: unknown[] = [];
    const call = method === 'GET' ? client.get(url) : client.post(url, {});
    call.subscribe({ error: (error: unknown) => errors.push(error) });
    http.expectOne({ method, url }).flush(null, { status, statusText: 'x' });
    return errors;
  };

  it('ends the session in the UI on a 401 of a guarded call, closes dialogs and opens the sign-in page', () => {
    setUp('/mailboxes?x=1');

    const errors = send('GET', '/api/notes', 401);

    expect(markSignedOut).toHaveBeenCalledTimes(1);
    expect(dismissAll).toHaveBeenCalledTimes(1);
    expect(navigate).toHaveBeenCalledWith(['/login'], { queryParams: { returnUrl: '/mailboxes?x=1' } });
    expect(errors.length).toBe(1);
  });

  it('treats a 401 of the password change as an ended session', () => {
    setUp('/notes');

    send('POST', '/api/session/password', 401);

    expect(markSignedOut).toHaveBeenCalledTimes(1);
    expect(navigate).toHaveBeenCalledWith(['/login'], { queryParams: { returnUrl: '/notes' } });
  });

  it.each([
    ['POST', '/api/session/login'],
    ['GET', '/api/session'],
    ['POST', '/api/session/logout'],
    ['POST', '/api/session/setup'],
  ] as const)('leaves a 401 of the anonymous session route %s %s to its caller (no loop)', (method, url) => {
    setUp('/notes');

    const errors = send(method, url, 401);

    expect(markSignedOut).not.toHaveBeenCalled();
    expect(dismissAll).not.toHaveBeenCalled();
    expect(navigate).not.toHaveBeenCalled();
    expect(errors.length).toBe(1);
  });

  it('does nothing on another status', () => {
    setUp('/notes');

    const errors = send('GET', '/api/notes', 404);

    expect(markSignedOut).not.toHaveBeenCalled();
    expect(navigate).not.toHaveBeenCalled();
    expect(errors.length).toBe(1);
  });

  it('does nothing on a 401 outside /api', () => {
    setUp('/notes');

    send('GET', '/assets/x.json', 401);

    expect(markSignedOut).not.toHaveBeenCalled();
    expect(navigate).not.toHaveBeenCalled();
  });

  it.each(['/login', '/login?returnUrl=%2Fnotes', '/setup'])('does not navigate while already on %s', (currentUrl) => {
    setUp(currentUrl);

    send('GET', '/api/notes', 401);

    expect(markSignedOut).toHaveBeenCalledTimes(1);
    expect(navigate).not.toHaveBeenCalled();
  });

  it('navigates once when several guarded calls answer 401 in a row', () => {
    setUp('/notes');

    send('GET', '/api/notes', 401);
    send('GET', '/api/source-accounts', 401);
    send('GET', '/api/messages/bulk', 401);

    expect(navigate).toHaveBeenCalledTimes(1);
    expect(navigate).toHaveBeenCalledWith(['/login'], { queryParams: { returnUrl: '/notes' } });
  });

  it('navigates once when the 401 answers arrive while the sign-in navigation is still running', () => {
    setUp('/notes');
    const calls = ['/api/notes', '/api/source-accounts', '/api/messages/bulk'].map((url) => {
      const errors: unknown[] = [];
      client.get(url).subscribe({ error: (error: unknown) => errors.push(error) });
      return { url, errors };
    });

    calls.forEach((call) => http.expectOne({ method: 'GET', url: call.url }).flush(null, { status: 401, statusText: 'x' }));

    expect(navigate).toHaveBeenCalledTimes(1);
    expect(calls.every((call) => call.errors.length === 1)).toBe(true);
  });

  it('uses the target of a navigation that is still running as the return URL', async () => {
    setUp(null, [{ path: 'mailboxes', canActivate: [() => new Subject<boolean>()], children: [] }]);
    void router.navigateByUrl('/mailboxes?tab=1');
    await Promise.resolve();
    expect(router.currentNavigation()).not.toBeNull();

    send('GET', '/api/notes', 401);

    expect(navigate).toHaveBeenCalledWith(['/login'], { queryParams: { returnUrl: '/mailboxes?tab=1' } });
  });

  it('does not navigate again while a running navigation already leads to the sign-in page', async () => {
    setUp(null, [{ path: 'login', canActivate: [() => new Subject<boolean>()], children: [] }]);
    void router.navigateByUrl('/login');
    await Promise.resolve();

    send('GET', '/api/notes', 401);

    expect(navigate).not.toHaveBeenCalled();
  });
});
