// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { DataMessagesService } from './data-messages.service';

describe('DataMessagesService', () => {
  let service: DataMessagesService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(DataMessagesService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('asks for the stored bulk mail with the filter and the page', () => {
    service.bulk({ waitingOnly: false, page: 1, pageSize: 50 }).subscribe();

    const request = http.expectOne((candidate) => candidate.url === '/api/messages/bulk');
    expect(request.request.method).toBe('GET');
    expect(request.request.params.toString()).toBe('waitingOnly=false&page=1&pageSize=50');
    request.flush({ items: [], totalCount: 0, page: 1, pageSize: 50 });
  });

  it('sends waitingOnly=true for the waiting ones', () => {
    service.bulk({ waitingOnly: true, page: 3, pageSize: 50 }).subscribe();

    const request = http.expectOne((candidate) => candidate.url === '/api/messages/bulk');
    expect(request.request.params.toString()).toBe('waitingOnly=true&page=3&pageSize=50');
    request.flush({ items: [], totalCount: 0, page: 3, pageSize: 50 });
  });

  it('asks for the given-up messages with page and page size only', () => {
    service.failed(2, 50).subscribe();

    const request = http.expectOne((candidate) => candidate.url === '/api/messages/failed');
    expect(request.request.method).toBe('GET');
    expect(request.request.params.toString()).toBe('page=2&pageSize=50');
    request.flush({ items: [], totalCount: 0, page: 2, pageSize: 50 });
  });
});
