// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { DistillSettings } from '../../domain/models/settings/distill-settings.interface';
import { PollingSettings } from '../../domain/models/settings/polling-settings.interface';
import { DataSettingsService } from './data-settings.service';

describe('DataSettingsService', () => {
  let service: DataSettingsService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(DataSettingsService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('reads the effective settings with GET /api/settings', () => {
    let settings: DistillSettings | undefined;
    service.get().subscribe((value) => (settings = value));

    http.expectOne({ method: 'GET', url: '/api/settings' }).flush({ noteLanguage: 'de', dailyTokenBudget: 250000, tokensUsedToday: 1200, startGreeting: 'Model' });

    expect(settings).toEqual({ noteLanguage: 'de', dailyTokenBudget: 250000, tokensUsedToday: 1200, startGreeting: 'Model' });
  });

  it('stores the settings with PUT /api/settings and exactly the two fields', () => {
    service.update({ noteLanguage: 'en-GB', dailyTokenBudget: 0 }).subscribe();

    const request = http.expectOne({ method: 'PUT', url: '/api/settings' });
    expect(request.request.body).toEqual({ noteLanguage: 'en-GB', dailyTokenBudget: 0 });
    request.flush(null, { status: 204, statusText: 'No Content' });
  });

  it('reports the UI language with PUT /api/settings/note-language/ui-language and exactly the language', () => {
    let done = false;
    service.followUiLanguage({ language: 'fr' }).subscribe(() => (done = true));

    const request = http.expectOne({ method: 'PUT', url: '/api/settings/note-language/ui-language' });
    expect(request.request.body).toEqual({ language: 'fr' });
    request.flush(null, { status: 204, statusText: 'No Content' });
    expect(done).toBe(true);
  });

  it('reads the schedule of the automatic reading with GET /api/settings/polling', () => {
    let polling: PollingSettings | undefined;
    service.polling().subscribe((value) => (polling = value));

    http
      .expectOne({ method: 'GET', url: '/api/settings/polling' })
      .flush({ autoPollingEnabled: true, pollIntervalMinutes: 15, disabledByServer: false });

    expect(polling).toEqual({ autoPollingEnabled: true, pollIntervalMinutes: 15, disabledByServer: false });
  });

  it('stores the schedule with PUT /api/settings/polling and exactly the two fields', () => {
    service.updatePolling({ autoPollingEnabled: false, pollIntervalMinutes: 30 }).subscribe();

    const request = http.expectOne({ method: 'PUT', url: '/api/settings/polling' });
    expect(request.request.body).toEqual({ autoPollingEnabled: false, pollIntervalMinutes: 30 });
    request.flush(null, { status: 204, statusText: 'No Content' });
  });
});
