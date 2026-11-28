// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Shows the sign-in page only to someone without a session: a signed-in owner goes to the dashboard, a missing owner to the
 * setup. When the API does not answer, the page opens and shows that.
 */
import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { map } from 'rxjs';
import { DEFAULT_SIGNED_IN_URL, SETUP_URL } from '../../domain/constants/app-paths.constants';
import { SessionService } from './session.service';

export const signedOutGuard: CanActivateFn = () => {
  const session = inject(SessionService);
  const router = inject(Router);
  return session.refresh().pipe(
    map((state) => {
      if (state === 'SignedIn') return router.parseUrl(DEFAULT_SIGNED_IN_URL);
      if (state === 'SetupRequired') return router.parseUrl(SETUP_URL);
      return true;
    }),
  );
};
