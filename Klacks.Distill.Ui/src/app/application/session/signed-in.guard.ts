// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Lets a page of the shell open only with a session: asks the API on every navigation, sends a missing owner to the
 * setup and everyone else to the sign-in page with the requested URL. When the API does not answer, the page never
 * opens; the sign-in page shows that Distill is not reachable and offers to try again.
 */
import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { map } from 'rxjs';
import { LOGIN_URL, RETURN_URL_PARAMETER, SETUP_URL } from '../../domain/constants/app-paths.constants';
import { safeReturnUrl } from '../../domain/helpers/return-url.helper';
import { SessionService } from './session.service';

export const signedInGuard: CanActivateFn = (_route, routerState) => {
  const session = inject(SessionService);
  const router = inject(Router);
  return session.refresh().pipe(
    map((state) => {
      if (state === 'SignedIn') return true;
      if (state === 'SetupRequired') return router.parseUrl(SETUP_URL);
      return router.createUrlTree([LOGIN_URL], { queryParams: { [RETURN_URL_PARAMETER]: safeReturnUrl(routerState.url) } });
    }),
  );
};
