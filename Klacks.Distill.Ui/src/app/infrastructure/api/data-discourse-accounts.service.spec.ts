// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { DiscourseAuthorisationStarted } from '../../domain/models/discourse/discourse-authorisation-started.interface';
import { DiscourseAuthorisationStatus } from '../../domain/models/discourse/discourse-authorisation-status.interface';
import { StartDiscourseAuthorisationRequest } from '../../domain/models/discourse/start-discourse-authorisation-request.interface';
import { DataDiscourseAccountsService } from './data-discourse-accounts.service';

const STARTED: DiscourseAuthorisationStarted = {
  authorisationId: 'a-1',
  userCode: 'ABCD-EFGH',
  activationUrl: 'https://forum.example/user-api-key/activate',
  expiresInSeconds: 600,
  pollIntervalSeconds: 5,
};

describe('DataDiscourseAccountsService', () => {
  let service: DataDiscourseAccountsService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(DataDiscourseAccountsService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('starts an authorisation with POST /api/discourse-accounts/authorisations, the body as given, and reads the 201 answer', () => {
    const body: StartDiscourseAuthorisationRequest = {
      forum: 'forum.example',
      displayName: 'Forum',
      processingMode: 'NotifyOnly',
      notifyPreviewEnabled: false,
    };
    let started: DiscourseAuthorisationStarted | undefined;
    service.start(body).subscribe((value) => (started = value));

    const request = http.expectOne({ method: 'POST', url: '/api/discourse-accounts/authorisations' });
    expect(request.request.body).toEqual(body);
    request.flush(STARTED, { status: 201, statusText: 'Created' });

    expect(started).toEqual(STARTED);
  });

  it('sends no key, no secret and no bot switch, because the API collects the key itself and the account has no bot switch', () => {
    service.start({ forum: 'forum.example', processingMode: 'Distill', notifyPreviewEnabled: true }).subscribe();

    const request = http.expectOne('/api/discourse-accounts/authorisations');
    expect(Object.keys(request.request.body as object).sort()).toEqual(['forum', 'notifyPreviewEnabled', 'processingMode']);
    request.flush(STARTED, { status: 201, statusText: 'Created' });
  });

  it('renews with POST /api/discourse-accounts/{id}/authorisations and an empty body', () => {
    let started: DiscourseAuthorisationStarted | undefined;
    service.renew('acc 1').subscribe((value) => (started = value));

    const request = http.expectOne({ method: 'POST', url: '/api/discourse-accounts/acc%201/authorisations' });
    expect(request.request.body).toBeNull();
    request.flush(STARTED, { status: 201, statusText: 'Created' });

    expect(started).toEqual(STARTED);
  });

  it('polls with POST /api/discourse-accounts/authorisations/{id}/poll and reads the state', () => {
    const answer: DiscourseAuthorisationStatus = { state: 'created', accountId: 'acc-1', forum: 'forum.example', userName: 'anna' };
    let status: DiscourseAuthorisationStatus | undefined;
    service.poll('a-1').subscribe((value) => (status = value));

    const request = http.expectOne({ method: 'POST', url: '/api/discourse-accounts/authorisations/a-1/poll' });
    expect(request.request.body).toBeNull();
    request.flush(answer);

    expect(status).toEqual(answer);
  });

  it('cancels with DELETE /api/discourse-accounts/authorisations/{id}', () => {
    let done = false;
    service.cancel('a-1').subscribe(() => (done = true));

    http.expectOne({ method: 'DELETE', url: '/api/discourse-accounts/authorisations/a-1' }).flush(null, { status: 204, statusText: 'No Content' });

    expect(done).toBe(true);
  });
});
