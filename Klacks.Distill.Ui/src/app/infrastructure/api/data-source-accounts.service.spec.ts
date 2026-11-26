// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { SourceAccountSummary } from '../../domain/models/mailboxes/source-account-summary.interface';
import { DataSourceAccountsService } from './data-source-accounts.service';

describe('DataSourceAccountsService', () => {
  let service: DataSourceAccountsService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(DataSourceAccountsService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('lists the mailboxes with GET /api/source-accounts', () => {
    let accounts: readonly SourceAccountSummary[] | undefined;
    service.list().subscribe((list) => (accounts = list));

    const request = http.expectOne({ method: 'GET', url: '/api/source-accounts' });
    request.flush([
      {
        id: 'a-1',
        displayName: 'Privat',
        host: 'imap.example.org',
        userName: 'me@example.org',
        folder: 'INBOX',
        isEnabled: true,
        lastSyncUtc: null,
        lastError: null,
        authKind: 'Password',
        needsSignIn: false,
      },
    ]);

    expect(accounts?.map((account) => account.displayName)).toEqual(['Privat']);
  });
});
