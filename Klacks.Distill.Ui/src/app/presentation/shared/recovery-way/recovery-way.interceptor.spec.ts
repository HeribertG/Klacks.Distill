// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpClient, HttpErrorResponse, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { ToastService } from '../../toast/toast.service';
import { RecoveryWayHandledError } from '../../../domain/errors/recovery-way-handled.error';
import { recoveryWayInterceptor } from './recovery-way.interceptor';

describe('recoveryWayInterceptor', () => {
  let http: HttpTestingController;
  let client: HttpClient;
  let showError: ReturnType<typeof vi.spyOn>;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(withInterceptors([recoveryWayInterceptor])), provideHttpClientTesting(), englishTranslation()],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    client = TestBed.inject(HttpClient);
    showError = vi.spyOn(TestBed.inject(ToastService), 'showError');
  });

  afterEach(() => http.verify());

  it('turns an announced change into a toast with its time and never into a success', () => {
    let done = false;
    let failure: unknown;
    client.post('/api/session/recovery-codes', null).subscribe({ next: () => (done = true), error: (error: unknown) => (failure = error) });

    http.expectOne('/api/session/recovery-codes').flush({ effectiveUtc: '2026-12-08T14:03:00Z' }, { status: 202, statusText: 'Accepted' });

    expect(done).toBe(false);
    expect(failure).toBeInstanceOf(RecoveryWayHandledError);
    expect(showError).toHaveBeenCalledTimes(1);
    expect(String(showError.mock.calls[0][0])).toContain('Announced.');
    expect(String(showError.mock.calls[0][0])).toContain('2026');
  });

  it('turns the restricted 403 into its own toast', () => {
    let failure: unknown;
    client.delete('/api/session/locks').subscribe({ error: (error: unknown) => (failure = error) });

    http.expectOne('/api/session/locks').flush(null, { status: 403, statusText: 'Forbidden', headers: { 'X-Distill-Restricted': 'recovery' } });

    expect(failure).toBeInstanceOf(RecoveryWayHandledError);
    expect(String(showError.mock.calls[0][0])).toContain('recovery code');
  });

  it('leaves every other 202 and 403 alone', () => {
    let accepted: unknown;
    let forbidden: unknown;
    client.post('/api/telegram/sign-in', null, { observe: 'response' }).subscribe((response) => (accepted = response.status));
    client.post('/api/session/recovery-codes', null).subscribe({ error: (error: unknown) => (forbidden = error) });
    client.post('/api/accounts/x', null, { observe: 'response' }).subscribe();

    http.expectOne('/api/telegram/sign-in').flush({ effectiveUtc: '2026-12-08T14:03:00Z' }, { status: 202, statusText: 'Accepted' });
    http.expectOne('/api/session/recovery-codes').flush(null, { status: 403, statusText: 'Forbidden', headers: { 'X-Distill-Fresh-Sign-In': 'required' } });
    http.expectOne('/api/accounts/x').flush({}, { status: 202, statusText: 'Accepted' });

    expect(accepted).toBe(202);
    expect(forbidden).toBeInstanceOf(HttpErrorResponse);
    expect(showError).not.toHaveBeenCalled();
  });
});
