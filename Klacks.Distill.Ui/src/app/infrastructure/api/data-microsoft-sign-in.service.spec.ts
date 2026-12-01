// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpResponse, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { MicrosoftSignInCompletion } from '../../domain/models/microsoft/microsoft-sign-in-completion.interface';
import { MicrosoftSignInStart } from '../../domain/models/microsoft/microsoft-sign-in-start.interface';
import { DataMicrosoftSignInService } from './data-microsoft-sign-in.service';

const STARTED: MicrosoftSignInStart = {
  signInId: 's-1',
  userCode: 'ABCD-EFGH',
  verificationUri: 'https://microsoft.com/devicelogin',
  expiresUtc: '2026-11-26T10:15:00Z',
  intervalSeconds: 5,
};

describe('DataMicrosoftSignInService', () => {
  let service: DataMicrosoftSignInService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(DataMicrosoftSignInService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('starts the sign-in of a new mailbox with POST /api/microsoft-sign-ins, name and address', () => {
    let answer: MicrosoftSignInStart | undefined;
    service.start({ displayName: 'Privat', mailboxAddress: 'me@outlook.com' }).subscribe((value) => (answer = value));

    const request = http.expectOne({ method: 'POST', url: '/api/microsoft-sign-ins' });
    expect(request.request.body).toEqual({ displayName: 'Privat', mailboxAddress: 'me@outlook.com' });
    request.flush(STARTED);

    expect(answer).toEqual(STARTED);
  });

  it('starts a renewal with POST /api/microsoft-sign-ins/accounts/{id} and no body', () => {
    service.renew('a/1').subscribe();

    const request = http.expectOne({ method: 'POST', url: '/api/microsoft-sign-ins/accounts/a%2F1' });
    expect(request.request.body).toBeNull();
    request.flush(STARTED);
  });

  it('starts the open-link setup with POST /api/microsoft-sign-ins/accounts/{id}/open-links and no body', () => {
    service.startOpenLinks('a/1').subscribe();

    const request = http.expectOne({ method: 'POST', url: '/api/microsoft-sign-ins/accounts/a%2F1/open-links' });
    expect(request.request.body).toBeNull();
    request.flush(STARTED);
  });

  it('asks with POST /api/microsoft-sign-ins/{id}/complete and no body, and hands over the status of 202 with an empty body', () => {
    let response: HttpResponse<MicrosoftSignInCompletion | null> | undefined;
    service.complete('s-1').subscribe((value) => (response = value));

    const request = http.expectOne({ method: 'POST', url: '/api/microsoft-sign-ins/s-1/complete' });
    expect(request.request.body).toBeNull();
    request.flush(null, { status: 202, statusText: 'Accepted' });

    expect(response?.status).toBe(202);
    expect(response?.body).toBeNull();
  });

  it('hands over 201 with the completion', () => {
    const completion: MicrosoftSignInCompletion = { accountId: 'a-1', renewed: false, mailboxVerified: true };
    let response: HttpResponse<MicrosoftSignInCompletion | null> | undefined;
    service.complete('s-1').subscribe((value) => (response = value));

    http.expectOne('/api/microsoft-sign-ins/s-1/complete').flush(completion, { status: 201, statusText: 'Created' });

    expect(response?.status).toBe(201);
    expect(response?.body).toEqual(completion);
  });
});
