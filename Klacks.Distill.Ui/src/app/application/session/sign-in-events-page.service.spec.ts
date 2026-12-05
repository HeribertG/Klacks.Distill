// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { SignInEvent } from '../../domain/models/session/sign-in-event.interface';
import { PagedList } from '../../domain/models/shared/paged-list.interface';
import { SignInEventsPageService } from './sign-in-events-page.service';

const EVENTS_URL = '/api/session/events';
const pageOf = (page: number, totalCount: number): PagedList<SignInEvent> => ({ items: [], totalCount, page, pageSize: 10 });

describe('SignInEventsPageService', () => {
  let service: SignInEventsPageService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), SignInEventsPageService] });
    service = TestBed.inject(SignInEventsPageService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    try {
      http.verify({ ignoreCancelled: true });
    } finally {
      TestBed.resetTestingModule();
    }
  });

  it('keeps the page asked for and lets a newer page replace an older answer', () => {
    service.load(2);
    const older = http.expectOne((request) => request.url === EVENTS_URL && request.params.get('page') === '2');
    service.load(3);
    const newer = http.expectOne((request) => request.url === EVENTS_URL && request.params.get('page') === '3');

    expect(older.cancelled).toBe(true);
    newer.flush(pageOf(3, 30));

    expect(service.page()).toBe(3);
    expect(service.events.result()?.page).toBe(3);
    expect(service.events.loading()).toBe(false);
  });

  it('starts at page 1', () => {
    service.load();

    http.expectOne((request) => request.url === EVENTS_URL && request.params.get('page') === '1').flush(pageOf(1, 0));
    expect(service.page()).toBe(1);
  });
});
