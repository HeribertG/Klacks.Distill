// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Answers a 403 that carries the fresh sign-in mark of the API (a protected change after more than 15 minutes since the last sign-in)
 * with the step-up dialog, and after a confirmed step-up sends the same request once more. The repeat goes only through the
 * interceptors after this one, so a second refusal is passed on and never opens the dialog again (no loop). A request whose body
 * carries a one-time code (ONE_TIME_CODE_ROUTES) is not repeated, because the step-up used that time step: it fails with
 * StepUpConfirmedError and its dialog asks for the next code. A cancelled dialog passes the original 403 on. Every other 403 (request
 * guard, origin check) is passed on untouched. The mark FRESH_PASSKEY_REQUIRED (lifting the locks) opens the dialog with the passkey
 * only, because no other confirmation is accepted there.
 */
import { HttpErrorResponse, HttpInterceptorFn, HttpRequest } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, switchMap, throwError } from 'rxjs';
import { ONE_TIME_CODE_ROUTES } from '../../../domain/constants/api-routes.constants';
import { FRESH_PASSKEY_REQUIRED, FRESH_SIGN_IN_HEADER, FRESH_SIGN_IN_REQUIRED } from '../../../domain/constants/fresh-sign-in.constants';
import { HttpStatus } from '../../../domain/constants/http-status.constants';
import { pathWithoutQuery } from '../../../domain/helpers/api-url.helper';
import { StepUpConfirmedError } from './step-up-confirmed.error';
import { StepUpDialogService } from './step-up-dialog.service';

const FRESH_MARKS: readonly (string | null)[] = [FRESH_SIGN_IN_REQUIRED, FRESH_PASSKEY_REQUIRED];

const freshMarkOf = (error: unknown): string | null => {
  if (!(error instanceof HttpErrorResponse) || error.status !== HttpStatus.FORBIDDEN) return null;
  const mark = error.headers.get(FRESH_SIGN_IN_HEADER);
  return FRESH_MARKS.includes(mark) ? mark : null;
};

const carriesOneTimeCode = (request: HttpRequest<unknown>): boolean =>
  request.body !== null && ONE_TIME_CODE_ROUTES.includes(pathWithoutQuery(request.url));

export const freshSignInInterceptor: HttpInterceptorFn = (request, next) => {
  const stepUp = inject(StepUpDialogService);
  return next(request).pipe(
    catchError((error: unknown) => {
      const mark = freshMarkOf(error);
      if (mark === null) return throwError(() => error);
      return stepUp.confirm(mark === FRESH_PASSKEY_REQUIRED).pipe(
        switchMap((confirmed) => {
          if (!confirmed) return throwError(() => error);
          return carriesOneTimeCode(request) ? throwError(() => new StepUpConfirmedError()) : next(request);
        }),
      );
    }),
  );
};
