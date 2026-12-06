// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { PlatformLocation } from '@angular/common';
import { MockPlatformLocation } from '@angular/common/testing';
import { ApplicationRef } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ActivatedRouteSnapshot, CanActivateFn, GuardResult, provideRouter, Router, RouterStateSnapshot, UrlTree } from '@angular/router';
import { firstValueFrom, isObservable, of } from 'rxjs';
import { SessionState } from '../../domain/models/session/session-state.type';
import { SessionService } from './session.service';
import { setupRequiredGuard } from './setup-required.guard';
import { signedInGuard } from './signed-in.guard';
import { signedOutGuard } from './signed-out.guard';

describe('session guards', () => {
  const run = async (guard: CanActivateFn, state: SessionState | null, url = '/mailboxes'): Promise<string | boolean> => {
    TestBed.resetTestingModule();
    TestBed.configureTestingModule({
      providers: [provideRouter([]), { provide: SessionService, useValue: { refresh: () => of(state) } }],
    });
    const result = TestBed.runInInjectionContext(() =>
      guard({} as ActivatedRouteSnapshot, { url } as RouterStateSnapshot),
    );
    const resolved: GuardResult = isObservable(result) ? await firstValueFrom(result) : await result;
    if (resolved instanceof UrlTree) return TestBed.inject(Router).serializeUrl(resolved);
    return resolved === true;
  };

  afterEach(() => TestBed.resetTestingModule());

  describe('signedInGuard', () => {
    it('opens the page with a session', async () => {
      expect(await run(signedInGuard, 'SignedIn')).toBe(true);
    });

    it('sends a missing owner to the setup', async () => {
      expect(await run(signedInGuard, 'SetupRequired')).toBe('/setup');
    });

    it('sends a signed-out owner to the sign-in page with the requested page', async () => {
      expect(await run(signedInGuard, 'SignedOut')).toBe('/login?returnUrl=%2Fmailboxes');
    });

    it('never opens the page when the API did not answer, but the sign-in page that shows it', async () => {
      expect(await run(signedInGuard, null)).toBe('/login?returnUrl=%2Fmailboxes');
    });

    it('does not carry a sign-in page or a foreign target as return URL', async () => {
      expect(await run(signedInGuard, 'SignedOut', '/login')).toBe('/login?returnUrl=%2Fdashboard');
      expect(await run(signedInGuard, 'SignedOut', '//evil.example')).toBe('/login?returnUrl=%2Fdashboard');
    });
  });

  describe('signedOutGuard', () => {
    it('opens the sign-in page without a session', async () => {
      expect(await run(signedOutGuard, 'SignedOut')).toBe(true);
    });

    it('opens the sign-in page when the API did not answer (it shows that)', async () => {
      expect(await run(signedOutGuard, null)).toBe(true);
    });

    it('sends a signed-in owner to the dashboard and a missing owner to the setup', async () => {
      expect(await run(signedOutGuard, 'SignedIn')).toBe('/dashboard');
      expect(await run(signedOutGuard, 'SetupRequired')).toBe('/setup');
    });
  });

  describe('setupRequiredGuard', () => {
    it('opens the first-start page while no owner exists', async () => {
      expect(await run(setupRequiredGuard, 'SetupRequired')).toBe(true);
    });

    it('sends everyone else away', async () => {
      expect(await run(setupRequiredGuard, 'SignedIn')).toBe('/dashboard');
      expect(await run(setupRequiredGuard, 'SignedOut')).toBe('/login');
      expect(await run(setupRequiredGuard, null)).toBe('/login');
    });

    it('leaves no setup code in the address or the history when an opened setup link meets a finished setup', async () => {
      const platform = new MockPlatformLocation({ startUrl: 'http://distill.test/setup#code=ABCD-EFGH-JKMN-PQRS' });
      TestBed.resetTestingModule();
      TestBed.configureTestingModule({
        providers: [
          provideRouter([
            { path: 'setup', canActivate: [setupRequiredGuard], children: [] },
            { path: 'login', children: [] },
          ]),
          { provide: PlatformLocation, useValue: platform },
          { provide: SessionService, useValue: { refresh: () => of('SignedOut') } },
        ],
      });
      const router = TestBed.inject(Router);

      router.initialNavigation();
      await TestBed.inject(ApplicationRef).whenStable();

      expect(platform.url).toBe('/login');
      platform.back();
      expect(platform.url).toBe('/login');
    });
  });
});
