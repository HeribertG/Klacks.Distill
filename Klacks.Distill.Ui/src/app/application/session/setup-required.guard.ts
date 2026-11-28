// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Shows the first-start page only while no owner exists; otherwise the dashboard (signed in) or the sign-in page (signed
 * out, or the API did not answer: the sign-in page shows that).
 */
import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { map } from 'rxjs';
import { DEFAULT_SIGNED_IN_URL, LOGIN_URL } from '../../domain/constants/app-paths.constants';
import { SessionService } from './session.service';

export const setupRequiredGuard: CanActivateFn = () => {
  const session = inject(SessionService);
  const router = inject(Router);
  return session.refresh().pipe(
    map((state) => {
      if (state === 'SetupRequired') return true;
      if (state === 'SignedIn') return router.parseUrl(DEFAULT_SIGNED_IN_URL);
      return router.parseUrl(LOGIN_URL);
    }),
  );
};
