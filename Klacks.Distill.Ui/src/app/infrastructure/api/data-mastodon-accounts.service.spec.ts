// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { CreateMastodonAccountRequest } from '../../domain/models/mastodon/create-mastodon-account-request.interface';
import { MastodonAccountCreated } from '../../domain/models/mastodon/mastodon-account-created.interface';
import { DataMastodonAccountsService } from './data-mastodon-accounts.service';

const TOKEN = 'AbCdEf0123456789secretToken';

describe('DataMastodonAccountsService', () => {
  let service: DataMastodonAccountsService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(DataMastodonAccountsService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('creates an account with POST /api/mastodon-accounts, the body as given, and reads the 201 answer', () => {
    const body: CreateMastodonAccountRequest = {
      instance: 'https://mastodon.example/',
      accessToken: TOKEN,
      displayName: 'Anna',
      processingMode: 'NotifyOnly',
      notifyPreviewEnabled: false,
      includeBotMessages: false,
    };
    const answer: MastodonAccountCreated = { accountId: 'm-1', instanceHost: 'mastodon.example', acct: 'anna@mastodon.example', scopesProven: false };
    let created: MastodonAccountCreated | undefined;
    service.create(body).subscribe((value) => (created = value));

    const request = http.expectOne({ method: 'POST', url: '/api/mastodon-accounts' });
    expect(request.request.body).toEqual(body);
    request.flush(answer, { status: 201, statusText: 'Created' });

    expect(created).toEqual(answer);
  });

  it('renews the token with PUT /api/mastodon-accounts/{id}/token, the id encoded, and gets 204 without a body', () => {
    let completed = false;
    service.renewToken('m/1', TOKEN).subscribe({ complete: () => (completed = true) });

    const request = http.expectOne({ method: 'PUT', url: '/api/mastodon-accounts/m%2F1/token' });
    expect(request.request.body).toEqual({ accessToken: TOKEN });
    request.flush(null, { status: 204, statusText: 'No Content' });

    expect(completed).toBe(true);
  });

  it('never puts the token into an address', () => {
    service.renewToken('m-1', TOKEN).subscribe();

    const request = http.expectOne('/api/mastodon-accounts/m-1/token');
    expect(request.request.urlWithParams).not.toContain(TOKEN);
    request.flush(null, { status: 204, statusText: 'No Content' });
  });
});
