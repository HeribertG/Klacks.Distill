// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { PlatformLocation } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { MockPlatformLocation } from '@angular/common/testing';
import { ApplicationInitStatus } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { TranslateService } from '@ngx-translate/core';
import { appConfig } from './app.config';
import { routes } from './app.routes';
import { DEFAULT_SIGNED_IN_URL } from './domain/constants/app-paths.constants';
import { DashboardComponent } from './presentation/workplace/dashboard/dashboard.component';
import { ProfileHomeComponent } from './presentation/workplace/profile/profile-home/profile-home.component';
import { HEADER_SEARCH_ROUTE_DATA, MESSAGES_HEADER_SEARCH, NOTES_HEADER_SEARCH } from './presentation/surface/header/header-search.constants';
import { SessionService } from './application/session/session.service';
import { SetupLinkCodeService } from './application/session/setup-link-code.service';
import { setupRequiredGuard } from './application/session/setup-required.guard';
import { signedInGuard } from './application/session/signed-in.guard';
import { signedOutGuard } from './application/session/signed-out.guard';

const LANGUAGE_FILE_PREFIX = './assets/i18n/';

describe('appConfig', () => {
  const start = () => {
    TestBed.configureTestingModule({ providers: [...appConfig.providers, provideHttpClientTesting()] });
    return { http: TestBed.inject(HttpTestingController), init: TestBed.inject(ApplicationInitStatus) };
  };

  beforeEach(() => localStorage.clear());

  afterEach(() => {
    vi.restoreAllMocks();
    document.documentElement.removeAttribute('lang');
    document.documentElement.removeAttribute('data-theme');
    TestBed.resetTestingModule();
  });

  it('loads only the file of the browser language, with the build key, before the first page, and applies the theme', async () => {
    vi.spyOn(navigator, 'language', 'get').mockReturnValue('de-CH');
    const { http, init } = start();

    expect(init.done).toBe(false);
    http.expectOne(`${LANGUAGE_FILE_PREFIX}de.json?v=dev`).flush({ 'common.save': 'Speichern' });
    await init.donePromise;

    http.verify();
    expect(TestBed.inject(TranslateService).instant('common.save')).toBe('Speichern');
    expect(document.documentElement.lang).toBe('de');
    expect(['light', 'dark']).toContain(document.documentElement.getAttribute('data-theme'));
  });

  it('takes the setup code out of the address of the setup link before the first page', async () => {
    const platform = new MockPlatformLocation({ startUrl: 'http://distill.test/setup#code=ABCD-EFGH-JKMN-PQRS' });
    TestBed.configureTestingModule({
      providers: [...appConfig.providers, provideHttpClientTesting(), { provide: PlatformLocation, useValue: platform }],
    });
    const init = TestBed.inject(ApplicationInitStatus);
    TestBed.inject(HttpTestingController).match(() => true).forEach((request) => request.flush({}));
    await init.donePromise;

    expect(platform.url).toBe('/setup');
    expect(TestBed.inject(SetupLinkCodeService).take()).toBe('ABCD-EFGH-JKMN-PQRS');
  });

  it('marks API requests with the request-guard header and ends the UI session on a 401', async () => {
    const { http, init } = start();
    const languageFile = http.expectOne((request) => request.url.startsWith(LANGUAGE_FILE_PREFIX));
    expect(languageFile.request.headers.has('X-Distill-Request')).toBe(false);
    languageFile.flush({});
    await init.donePromise;
    const client = TestBed.inject(HttpClient);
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
  });

  it('guards the pages: setup, sign-in and the shell ask the session', () => {
    const byPath = new Map(routes.map((route) => [route.path, route]));

    expect(byPath.get('setup')?.canActivate).toEqual([setupRequiredGuard]);
    expect(byPath.get('login')?.canActivate).toEqual([signedOutGuard]);
    expect(byPath.get('')?.canActivate).toEqual([signedInGuard]);
    expect(byPath.get('')?.runGuardsAndResolvers).toBe('always');
  });

  it('offers the header search only on the notes and the messages page, and sign-in and setup have no shell and no search', () => {
    const byPath = new Map(routes.map((route) => [route.path, route]));
    const pages = byPath.get('')?.children ?? [];
    const searchOf = (path: string) => pages.find((route) => route.path === path)?.data?.[HEADER_SEARCH_ROUTE_DATA];

    expect(searchOf('notes')).toEqual(NOTES_HEADER_SEARCH);
    expect(searchOf('messages')).toEqual(MESSAGES_HEADER_SEARCH);
    expect(pages.filter((route) => route.data?.[HEADER_SEARCH_ROUTE_DATA]).map((route) => route.path)).toEqual(['notes', 'messages']);
    for (const path of ['setup', 'login']) {
      expect(byPath.get(path)?.component).toBeUndefined();
      expect(byPath.get(path)?.data).toBeUndefined();
    }
  });

  it('opens the dashboard by default inside the shell, also for an unknown path, without a header search', async () => {
    const byPath = new Map(routes.map((route) => [route.path, route]));
    const pages = byPath.get('')?.children ?? [];
    const dashboard = pages.find((route) => route.path === 'dashboard');

    expect(pages.find((route) => route.path === '')).toEqual({ path: '', pathMatch: 'full', redirectTo: 'dashboard' });
    expect(byPath.get('**')?.redirectTo).toBe('');
    expect(dashboard?.data).toBeUndefined();
    expect(await dashboard?.loadComponent?.()).toBe(DashboardComponent);
    expect(DEFAULT_SIGNED_IN_URL).toBe('/dashboard');
  });

  it('opens the profile page inside the shell, without a header search', async () => {
    const pages = new Map(routes.map((route) => [route.path, route])).get('')?.children ?? [];
    const profile = pages.find((route) => route.path === 'profile');

    expect(profile?.data).toBeUndefined();
    expect(await profile?.loadComponent?.()).toBe(ProfileHomeComponent);
  });
});
