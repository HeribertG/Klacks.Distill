// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpErrorResponse } from '@angular/common/http';
import { statusOf } from './http-status.helper';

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
