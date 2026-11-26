// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Adds the request-guard header of the Distill API (X-Distill-Request: 1) to every request below /api. The API refuses
 * every state-changing request without it (CSRF defence on top of the SameSite cookie).
 */
import { HttpInterceptorFn } from '@angular/common/http';
import { REQUEST_GUARD_HEADER_NAME, REQUEST_GUARD_HEADER_VALUE } from '../../domain/constants/request-header.constants';
import { isApiUrl } from '../../domain/helpers/api-url.helper';

export const distillRequestInterceptor: HttpInterceptorFn = (request, next) =>
  isApiUrl(request.url)
    ? next(request.clone({ setHeaders: { [REQUEST_GUARD_HEADER_NAME]: REQUEST_GUARD_HEADER_VALUE } }))
    : next(request);
