// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { startGreetingOf } from '../../testing/start-greeting.testing';
import { DataStartGreetingService } from './data-start-greeting.service';

describe('DataStartGreetingService', () => {
  let http: HttpTestingController;
  let service: DataStartGreetingService;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    service = TestBed.inject(DataStartGreetingService);
  });

  afterEach(() => http.verify());

  it('posts the language and the last look and returns the greeting', () => {
    const answer = startGreetingOf();
    let result: unknown = 'none';
    service.welcome({ language: 'de', sinceUtc: '2026-12-02T08:00:00.000Z' }).subscribe((value) => (result = value));

    const request = http.expectOne({ method: 'POST', url: '/api/assistant/welcome' });
    expect(request.request.body).toEqual({ language: 'de', sinceUtc: '2026-12-02T08:00:00.000Z' });
    request.flush(answer);

    expect(result).toEqual(answer);
  });

  it('answers null when the owner switched the greeting off (204)', () => {
    let result: unknown = 'none';
    service.welcome({ language: 'en' }).subscribe((value) => (result = value));

    http.expectOne('/api/assistant/welcome').flush(null, { status: 204, statusText: 'No Content' });

    expect(result).toBeNull();
  });
});
