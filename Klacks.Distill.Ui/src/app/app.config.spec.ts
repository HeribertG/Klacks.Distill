// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ApplicationInitStatus } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { TranslateService } from '@ngx-translate/core';
import { appConfig } from './app.config';
import { routes } from './app.routes';
import { SessionService } from './application/session/session.service';
import { setupRequiredGuard } from './application/session/setup-required.guard';
import { signedInGuard } from './application/session/signed-in.guard';
import { signedOutGuard } from './application/session/signed-out.guard';

describe('appConfig', () => {
  afterEach(() => {
    document.documentElement.removeAttribute('lang');
    document.documentElement.removeAttribute('data-theme');
    TestBed.resetTestingModule();
  });

  it('translates in the browser language and applies the theme before the first page', async () => {
    TestBed.configureTestingModule({ providers: appConfig.providers });

    await TestBed.inject(ApplicationInitStatus).donePromise;

    const expected = navigator.language.toLowerCase().startsWith('de') ? 'Speichern' : 'Save';
    expect(TestBed.inject(TranslateService).instant('common.save')).toBe(expected);
    expect(['light', 'dark']).toContain(document.documentElement.getAttribute('data-theme'));
    expect(document.documentElement.lang).toBe(navigator.language.toLowerCase().startsWith('de') ? 'de' : 'en');
  });

  it('marks API requests with the request-guard header and ends the UI session on a 401', async () => {
    TestBed.configureTestingModule({ providers: [...appConfig.providers, provideHttpClientTesting()] });
    await TestBed.inject(ApplicationInitStatus).donePromise;
    const client = TestBed.inject(HttpClient);
    const http = TestBed.inject(HttpTestingController);
    const session = TestBed.inject(SessionService);
    vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    session.state.set('SignedIn');

    client.post('/api/session/logout', null).subscribe();
    const logout = http.expectOne('/api/session/logout');
    expect(logout.request.headers.get('X-Distill-Request')).toBe('1');
    logout.flush(null, { status: 204, statusText: 'No Content' });

    client.get('/api/notes').subscribe({ error: () => undefined });
    http.expectOne('/api/notes').flush(null, { status: 401, statusText: 'Unauthorized' });
    expect(session.state()).toBe('SignedOut');
    http.verify();
    vi.restoreAllMocks();
  });

  it('guards the pages: setup, sign-in and the shell ask the session', () => {
    const byPath = new Map(routes.map((route) => [route.path, route]));

    expect(byPath.get('setup')?.canActivate).toEqual([setupRequiredGuard]);
    expect(byPath.get('login')?.canActivate).toEqual([signedOutGuard]);
    expect(byPath.get('')?.canActivate).toEqual([signedInGuard]);
    expect(byPath.get('')?.runGuardsAndResolvers).toBe('always');
  });
});
