// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpClient, HttpErrorResponse, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { freshSignInInterceptor } from './fresh-sign-in.interceptor';
import { StepUpConfirmedError } from './step-up-confirmed.error';
import { StepUpDialogService } from './step-up-dialog.service';

describe('freshSignInInterceptor', () => {
  let http: HttpTestingController;
  let client: HttpClient;
  let confirm: ReturnType<typeof vi.fn>;

  const setUp = (confirmed: boolean): void => {
    confirm = vi.fn(() => of(confirmed));
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([freshSignInInterceptor])),
        provideHttpClientTesting(),
        { provide: StepUpDialogService, useValue: { confirm } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    client = TestBed.inject(HttpClient);
  };

  afterEach(() => http.verify());

  const stale = { status: 403, statusText: 'Forbidden', headers: { 'X-Distill-Fresh-Sign-In': 'required' } };

  it('asks for the step-up on a 403 with the fresh sign-in mark and sends the request once more after it', () => {
    setUp(true);
    let done = false;
    client.post('/api/mcp/tokens', { name: 'x' }).subscribe(() => (done = true));

    http.expectOne('/api/mcp/tokens').flush(null, stale);
    const repeat = http.expectOne('/api/mcp/tokens');
    expect(repeat.request.body).toEqual({ name: 'x' });
    repeat.flush({});

    expect(confirm).toHaveBeenCalledTimes(1);
    expect(done).toBe(true);
  });

  it('does not send a request with a one-time code again after the step-up, but asks its dialog for the next code', () => {
    setUp(true);
    let failure: unknown;
    client.post('/api/session/totp/disable', { code: '123456' }).subscribe({ error: (error: unknown) => (failure = error) });

    http.expectOne('/api/session/totp/disable').flush(null, stale);

    expect(confirm).toHaveBeenCalledTimes(1);
    expect(failure).toBeInstanceOf(StepUpConfirmedError);
    http.expectNone('/api/session/totp/disable');
  });

  it('sends the start of a set-up without a code once more after the step-up', () => {
    setUp(true);
    client.post('/api/session/totp/enrolment', null).subscribe();

    http.expectOne('/api/session/totp/enrolment').flush(null, stale);
    http.expectOne('/api/session/totp/enrolment').flush({});

    expect(confirm).toHaveBeenCalledTimes(1);
  });

  it('opens the dialog for the passkey only when the mark asks for a passkey, and sends the request once more after it', () => {
    setUp(true);
    client.delete('/api/session/locks').subscribe();

    http
      .expectOne('/api/session/locks')
      .flush(null, { status: 403, statusText: 'Forbidden', headers: { 'X-Distill-Fresh-Sign-In': 'passkey' } });
    http.expectOne('/api/session/locks').flush(null);

    expect(confirm).toHaveBeenCalledWith(true);
  });

  it('asks for the usual step-up (not passkey only) on the mark required', () => {
    setUp(true);
    client.post('/api/mcp/tokens', { name: 'x' }).subscribe();

    http.expectOne('/api/mcp/tokens').flush(null, stale);
    http.expectOne('/api/mcp/tokens').flush({});

    expect(confirm).toHaveBeenCalledWith(false);
  });

  it('passes a second refusal of the repeat on and never opens the dialog twice (no loop)', () => {
    setUp(true);
    let failure: HttpErrorResponse | undefined;
    client.put('/api/mcp/settings', {}).subscribe({ error: (error: HttpErrorResponse) => (failure = error) });

    http.expectOne('/api/mcp/settings').flush(null, stale);
    http.expectOne('/api/mcp/settings').flush(null, stale);

    expect(confirm).toHaveBeenCalledTimes(1);
    expect(failure?.status).toBe(403);
  });

  it('passes the 403 on when the step-up was cancelled', () => {
    setUp(false);
    let failure: HttpErrorResponse | undefined;
    client.delete('/api/session/devices').subscribe({ error: (error: HttpErrorResponse) => (failure = error) });

    http.expectOne('/api/session/devices').flush(null, stale);

    expect(failure?.status).toBe(403);
    http.expectNone('/api/session/devices');
  });

  it('leaves every other 403 and every other status alone', () => {
    setUp(true);
    const failures: number[] = [];
    client.get('/api/notes').subscribe({ error: (error: HttpErrorResponse) => failures.push(error.status) });
    client.get('/api/settings').subscribe({ error: (error: HttpErrorResponse) => failures.push(error.status) });

    http.expectOne('/api/notes').flush(null, { status: 403, statusText: 'Forbidden' });
    http
      .expectOne('/api/settings')
      .flush(null, { status: 401, statusText: 'Unauthorized', headers: { 'X-Distill-Fresh-Sign-In': 'required' } });

    expect(failures).toEqual([403, 401]);
    expect(confirm).not.toHaveBeenCalled();
  });
});
