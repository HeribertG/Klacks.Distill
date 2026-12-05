// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpErrorResponse, HttpHeaders } from '@angular/common/http';
import { StepUpConfirmedError } from './step-up-confirmed.error';
import { totpCodeErrorKey } from './totp-code-error.helper';

describe('totpCodeErrorKey', () => {
  it('asks for the next code after a confirmed step-up', () => {
    expect(totpCodeErrorKey(new StepUpConfirmedError())).toEqual({ key: 'second-factor.error.next-code', params: {} });
  });

  it('shows the lock with its wait in minutes', () => {
    const locked = new HttpErrorResponse({ status: 429, headers: new HttpHeaders({ 'Retry-After': '90' }) });
    expect(totpCodeErrorKey(locked)).toEqual({ key: 'login.error.locked', params: { minutes: 2 } });
  });

  it('maps a wrong code and an impossible change to their keys', () => {
    expect(totpCodeErrorKey(new HttpErrorResponse({ status: 422 })).key).toBe('second-factor.error.code-wrong');
    expect(totpCodeErrorKey(new HttpErrorResponse({ status: 409 })).key).toBe('second-factor.error.not-possible');
  });
});