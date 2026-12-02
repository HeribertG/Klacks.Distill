// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { CreateHackerNewsAccountRequest } from '../../domain/models/hacker-news/create-hacker-news-account-request.interface';
import { HackerNewsAccountCreated } from '../../domain/models/hacker-news/hacker-news-account-created.interface';
import { DataHackerNewsAccountsService } from './data-hacker-news-accounts.service';

describe('DataHackerNewsAccountsService', () => {
  let service: DataHackerNewsAccountsService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(DataHackerNewsAccountsService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('creates an account with POST /api/hacker-news-accounts, the body as given, and reads the 201 answer', () => {
    const body: CreateHackerNewsAccountRequest = {
      userName: 'pg',
      displayName: 'Paul',
      processingMode: 'NotifyOnly',
      notifyPreviewEnabled: false,
    };
    const answer: HackerNewsAccountCreated = { accountId: 'h-1', userName: 'pg' };
    let created: HackerNewsAccountCreated | undefined;
    service.create(body).subscribe((value) => (created = value));

    const request = http.expectOne({ method: 'POST', url: '/api/hacker-news-accounts' });
    expect(request.request.body).toEqual(body);
    request.flush(answer, { status: 201, statusText: 'Created' });

    expect(created).toEqual(answer);
  });

  it('sends no token, no secret and no bot switch, because the account has none', () => {
    service.create({ userName: 'pg', processingMode: 'Distill', notifyPreviewEnabled: true }).subscribe();

    const request = http.expectOne('/api/hacker-news-accounts');
    expect(Object.keys(request.request.body as object).sort()).toEqual(['notifyPreviewEnabled', 'processingMode', 'userName']);
    request.flush({ accountId: 'h-1', userName: 'pg' }, { status: 201, statusText: 'Created' });
  });
});
