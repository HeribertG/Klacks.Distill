// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Ends the session in the UI when the API answers 401 to a guarded /api call (the cookie expired, the owner signed out
 * or changed the password elsewhere, or a reset ran): closes open dialogs, marks the session signed out and opens the
 * sign-in page with the current URL. The four anonymous session routes are left out: a 401 of the sign-in means "wrong
 * password", and the others never answer 401 for an ended session, so they cannot start a redirect loop. While the
 * sign-in or setup page is already open, nothing navigates. The error is passed on, so callers stop what they were
 * doing (pollers end).
 */
import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { catchError, throwError } from 'rxjs';
import { ANONYMOUS_SESSION_ROUTES } from '../../domain/constants/api-routes.constants';
import { LOGIN_URL, RETURN_URL_PARAMETER } from '../../domain/constants/app-paths.constants';
import { HttpStatus } from '../../domain/constants/http-status.constants';
import { isApiUrl, pathWithoutQuery } from '../../domain/helpers/api-url.helper';
import { isAuthPageUrl, safeReturnUrl } from '../../domain/helpers/return-url.helper';
import { SessionService } from './session.service';

export const sessionExpiredInterceptor: HttpInterceptorFn = (request, next) => {
  const session = inject(SessionService);
  const router = inject(Router);
  const modal = inject(NgbModal);
  return next(request).pipe(
    catchError((error: unknown) => {
      const expired =
        error instanceof HttpErrorResponse &&
        error.status === HttpStatus.UNAUTHORIZED &&
        isApiUrl(request.url) &&
        !ANONYMOUS_SESSION_ROUTES.includes(pathWithoutQuery(request.url));
      if (expired) {
        session.markSignedOut();
        modal.dismissAll();
        const currentUrl = router.url;
        if (!isAuthPageUrl(currentUrl)) {
          void router.navigate([LOGIN_URL], { queryParams: { [RETURN_URL_PARAMETER]: safeReturnUrl(currentUrl) } });
        }
      }
      return throwError(() => error);
    }),
  );
};
