// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Answers a 403 that carries the fresh sign-in mark of the API (a protected change after more than 15 minutes since the last sign-in)
 * with the step-up dialog, and after a confirmed step-up sends the same request once more. The repeat goes only through the
 * interceptors after this one, so a second refusal is passed on and never opens the dialog again (no loop). A cancelled dialog passes
 * the original 403 on. Every other 403 (request guard, origin check) is passed on untouched.
 */
import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, switchMap, throwError } from 'rxjs';
import { FRESH_SIGN_IN_HEADER, FRESH_SIGN_IN_REQUIRED } from '../../../domain/constants/fresh-sign-in.constants';
import { HttpStatus } from '../../../domain/constants/http-status.constants';
import { StepUpDialogService } from './step-up-dialog.service';

const asksForFreshSignIn = (error: unknown): boolean =>
  error instanceof HttpErrorResponse &&
  error.status === HttpStatus.FORBIDDEN &&
  error.headers.get(FRESH_SIGN_IN_HEADER) === FRESH_SIGN_IN_REQUIRED;

export const freshSignInInterceptor: HttpInterceptorFn = (request, next) => {
  const stepUp = inject(StepUpDialogService);
  return next(request).pipe(
    catchError((error: unknown) =>
      asksForFreshSignIn(error)
        ? stepUp.confirm().pipe(switchMap((confirmed) => (confirmed ? next(request) : throwError(() => error))))
        : throwError(() => error),
    ),
  );
};