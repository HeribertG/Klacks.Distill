// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { OwnerNotificationLanguageSyncService } from './owner-notification-language-sync.service';

const URL = '/api/owner-notifications/language';

describe('OwnerNotificationLanguageSyncService', () => {
  let service: OwnerNotificationLanguageSyncService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(OwnerNotificationLanguageSyncService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
    TestBed.resetTestingModule();
  });

  it('writes the chosen language and completes', () => {
    const done = vi.fn();
    service.follow('fr').subscribe({ complete: done });

    const request = http.expectOne({ method: 'PUT', url: URL });
    expect(request.request.body).toEqual({ language: 'fr' });
    request.flush(null, { status: 204, statusText: 'No Content' });

    expect(done).toHaveBeenCalled();
  });

  it.each([
    [500, 'Server Error'],
    [401, 'Unauthorized'],
    [400, 'Bad Request'],
  ])('swallows a failure (%s) and completes without an error', (status, statusText) => {
    const error = vi.fn();
    const done = vi.fn();
    service.follow('it').subscribe({ error, complete: done });

    http.expectOne({ method: 'PUT', url: URL }).flush(null, { status, statusText });

    expect(error).not.toHaveBeenCalled();
    expect(done).toHaveBeenCalled();
  });
});
