// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpErrorResponse, HttpHeaders } from '@angular/common/http';
import { retryAfterSeconds } from './retry-after.helper';

const refused = (value?: string): HttpErrorResponse =>
  new HttpErrorResponse({
    status: 429,
    headers: value === undefined ? new HttpHeaders() : new HttpHeaders({ 'Retry-After': value }),
  });

describe('retryAfterSeconds', () => {
  it('reads whole seconds', () => {
    expect(retryAfterSeconds(refused('287'))).toBe(287);
    expect(retryAfterSeconds(refused(' 60 '))).toBe(60);
  });

  it('answers null when the header is missing', () => {
    expect(retryAfterSeconds(refused())).toBeNull();
  });

  it('answers null for a date, a negative or a fractional value', () => {
    expect(retryAfterSeconds(refused('Wed, 21 Oct 2026 07:28:00 GMT'))).toBeNull();
    expect(retryAfterSeconds(refused('-5'))).toBeNull();
    expect(retryAfterSeconds(refused('1.5'))).toBeNull();
  });

  it('answers null for an error that is not an HTTP error', () => {
    expect(retryAfterSeconds(new Error('x'))).toBeNull();
  });
});
