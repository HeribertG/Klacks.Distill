// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { routes } from './app.routes';
import { CancelChangesComponent } from './presentation/auth/cancel-changes/cancel-changes.component';
import { ImprintComponent } from './presentation/legal/imprint/imprint.component';
import { LicenceComponent } from './presentation/legal/licence/licence.component';
import { PrivacyComponent } from './presentation/legal/privacy/privacy.component';
import { ThirdPartyLicencesComponent } from './presentation/legal/third-party-licences/third-party-licences.component';
import { SettingsComponent } from './presentation/workplace/settings/settings.component';

describe('the routes of the settings page', () => {
  const pages = routes.find((route) => route.path === '')?.children ?? [];

  afterEach(() => TestBed.resetTestingModule());

  it('opens the settings page inside the shell, without a header search', async () => {
    const settings = pages.find((route) => route.path === 'settings');

    expect(settings?.data).toBeUndefined();
    expect(await settings?.loadComponent?.()).toBe(SettingsComponent);
  });

  it.each([
    ['mailboxes', '/settings#accounts'],
    ['ai-settings', '/settings'],
  ])('sends the old address /%s to %s, so old links and bookmarks keep working', async (old, target) => {
    TestBed.configureTestingModule({ providers: [provideRouter([{ path: '', children: pages }])] });
    const router = TestBed.inject(Router);

    await router.navigateByUrl(`/${old}`);

    expect(router.url).toBe(target);
  });

  it('keeps no page of its own for the old addresses', () => {
    for (const path of ['mailboxes', 'ai-settings']) {
      const route = pages.find((entry) => entry.path === path);
      expect(route?.redirectTo).toBeDefined();
      expect(route?.loadComponent).toBeUndefined();
    }
  });
});

describe('the licence route', () => {
  it('is open without a session: outside the shell and without a guard', async () => {
    const licence = routes.find((route) => route.path === 'licence');

    expect(licence?.canActivate).toBeUndefined();
    expect(licence?.children).toBeUndefined();
    expect(await licence?.loadComponent?.()).toBe(LicenceComponent);
  });

  it('opens the licences of the components used without a session too', async () => {
    const thirdParty = routes.find((route) => route.path === 'licence/third-party');

    expect(thirdParty?.canActivate).toBeUndefined();
    expect(thirdParty?.children).toBeUndefined();
    expect(await thirdParty?.loadComponent?.()).toBe(ThirdPartyLicencesComponent);
  });

  it.each([
    ['imprint', ImprintComponent],
    ['privacy', PrivacyComponent],
  ])('opens the page /%s without a session too', async (path, component) => {
    const page = routes.find((route) => route.path === path);

    expect(page?.canActivate).toBeUndefined();
    expect(page?.children).toBeUndefined();
    expect(await page?.loadComponent?.()).toBe(component);
  });
});

describe('the page that cancels announced changes', () => {
  it('opens without a session and outside the shell, because a security alert links to it', async () => {
    const page = routes.find((route) => route.path === 'cancel-changes');

    expect(page?.canActivate).toBeUndefined();
    expect(page?.children).toBeUndefined();
    expect(await page?.loadComponent?.()).toBe(CancelChangesComponent);
  });
});
