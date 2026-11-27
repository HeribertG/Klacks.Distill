// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpErrorResponse } from '@angular/common/http';
import { isTransientStatus, statusOf } from './http-status.helper';

describe('isTransientStatus', () => {
  it.each([0, 408, 429, 500, 503, 504])('counts %i as a passing disturbance', (status) => {
    expect(isTransientStatus(status)).toBe(true);
  });

  it.each([502, 400, 401, 404, 409, 410, 412, 422, 424, 202, 200])('counts %i as a real answer', (status) => {
    expect(isTransientStatus(status)).toBe(false);
  });
});

describe('statusOf', () => {
  it('reads the status of an HTTP error', () => {
    expect(statusOf(new HttpErrorResponse({ status: 409 }))).toBe(409);
  });

  it('answers 0 for an error that is not an HTTP error', () => {
    expect(statusOf(new Error('x'))).toBe(0);
    expect(statusOf(undefined)).toBe(0);
  });

  it('answers 0 when the API was not reachable', () => {
    expect(statusOf(new HttpErrorResponse({ status: 0 }))).toBe(0);
  });
});
