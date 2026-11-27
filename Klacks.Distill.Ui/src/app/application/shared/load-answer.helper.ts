// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The one rule of the loaders for an answer: a value, or the status of the failure; a failure becomes the i18n key of its
 * text, except a 401, which gives none (the session interceptor opens the sign-in page).
 * @param request - The request of the loader
 * @param answer - The answer of that request
 */
import { catchError, map, Observable, of } from 'rxjs';
import { HttpStatus } from '../../domain/constants/http-status.constants';
import { errorKeyFor } from '../../domain/helpers/error-key.helper';
import { statusOf } from './http-status.helper';
import { LoadAnswer } from './load-answer.type';

export function toLoadAnswer<TValue>(request: Observable<TValue>): Observable<LoadAnswer<TValue>> {
  return request.pipe(
    map((value): LoadAnswer<TValue> => ({ ok: true, value })),
    catchError((error: unknown) => of<LoadAnswer<TValue>>({ ok: false, status: statusOf(error) })),
  );
}

export function errorKeyOfLoad<TValue>(answer: LoadAnswer<TValue>): string | null {
  if (answer.ok || answer.status === HttpStatus.UNAUTHORIZED) return null;
  return errorKeyFor(answer.status, {});
}
