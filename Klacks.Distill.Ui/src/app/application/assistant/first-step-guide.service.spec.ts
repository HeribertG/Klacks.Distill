// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { FirstStepGuideService } from './first-step-guide.service';

describe('FirstStepGuideService', () => {
  let allowed: boolean;
  let guide: FirstStepGuideService;
  let router: Router;

  beforeEach(() => {
    allowed = true;
    TestBed.configureTestingModule({
      providers: [provideRouter([{ path: 'settings', canActivate: [() => allowed], children: [] }])],
    });
    guide = TestBed.inject(FirstStepGuideService);
    router = TestBed.inject(Router);
  });

  afterEach(() => {
    TestBed.resetTestingModule();
  });

  it('opens the settings at the fragment of the step and keeps it for the page', async () => {
    guide.lead('ConnectAi');
    await new Promise((resolve) => setTimeout(resolve));

    expect(router.url).toBe('/settings#ai');
    expect(guide.target()).toBe('ai');
  });

  it('clears the fragment when the navigation is refused', async () => {
    allowed = false;

    guide.lead('ConnectSource');
    await new Promise((resolve) => setTimeout(resolve));

    expect(router.url).toBe('/');
    expect(guide.target()).toBeNull();
  });

  it('keeps the fragment when the page is already open at it and the router skips the navigation', async () => {
    await router.navigateByUrl('/settings#accounts');

    guide.lead('ConnectSource');
    await new Promise((resolve) => setTimeout(resolve));

    expect(guide.target()).toBe('accounts');
  });
});
