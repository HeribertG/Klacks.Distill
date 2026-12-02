// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Ends the session in the UI when the API answers 401 to a guarded /api call (the cookie expired, the owner signed out
 * or changed the password elsewhere, or a reset ran): closes open dialogs, marks the session signed out and opens the
 * sign-in page with the page the owner was on (the target of a navigation that is still running, else the current URL).
 * The four anonymous session routes are left out: a 401 of the sign-in means "wrong password", and the others never
 * answer 401 for an ended session, so they cannot start a redirect loop. Several calls that answer 401 together
 * navigate once: when the session is already signed out, or the sign-in or setup page is open or about to open,
 * nothing navigates. The error is passed on, so callers stop what they were doing (pollers end).
 */
import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, throwError } from 'rxjs';
import { ANONYMOUS_SESSION_ROUTES } from '../../domain/constants/api-routes.constants';
import { HttpStatus } from '../../domain/constants/http-status.constants';
import { isApiUrl, pathWithoutQuery } from '../../domain/helpers/api-url.helper';
import { SessionExpiryService } from './session-expiry.service';

export const sessionExpiredInterceptor: HttpInterceptorFn = (request, next) => {
  const expiry = inject(SessionExpiryService);
  return next(request).pipe(
    catchError((error: unknown) => {
      const expired =
        error instanceof HttpErrorResponse &&
        error.status === HttpStatus.UNAUTHORIZED &&
        isApiUrl(request.url) &&
        !ANONYMOUS_SESSION_ROUTES.includes(pathWithoutQuery(request.url));
      if (expired) {
        expiry.end();
      }
      return throwError(() => error);
    }),
  );
};
