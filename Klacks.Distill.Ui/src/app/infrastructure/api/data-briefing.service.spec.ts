// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { BriefingAnswer } from '../../domain/models/briefing/briefing-answer.interface';
import { BriefingSettings } from '../../domain/models/settings/briefing-settings.interface';
import { DataBriefingService } from './data-briefing.service';

describe('DataBriefingService', () => {
  let service: DataBriefingService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(DataBriefingService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('reads the briefing with GET /api/briefing', () => {
    const answer: BriefingAnswer = {
      offered: true, sinceUtc: '2026-12-11T08:00:00Z', untilUtc: '2026-12-11T13:00:00Z', newCount: 0, points: [], pauseHours: 3,
    };
    let read: BriefingAnswer | undefined;
    service.get().subscribe((value) => (read = value));

    http.expectOne({ method: 'GET', url: '/api/briefing' }).flush(answer);

    expect(read).toEqual(answer);
  });

  it('sends "seen" with POST /api/briefing/seen and exactly the end of the shown window', () => {
    service.seen({ untilUtc: '2026-12-11T13:00:00Z' }).subscribe();

    const request = http.expectOne({ method: 'POST', url: '/api/briefing/seen' });
    expect(request.request.body).toEqual({ untilUtc: '2026-12-11T13:00:00Z' });
    request.flush(null, { status: 204, statusText: 'No Content' });
  });

  it('reads and stores the briefing settings under /api/settings/briefing', () => {
    let read: BriefingSettings | undefined;
    service.settings().subscribe((value) => (read = value));
    http.expectOne({ method: 'GET', url: '/api/settings/briefing' }).flush({ sentenceEnabled: true, pauseHours: 3 });
    expect(read).toEqual({ sentenceEnabled: true, pauseHours: 3 });

    service.updateSettings({ sentenceEnabled: false, pauseHours: 6 }).subscribe();
    const request = http.expectOne({ method: 'PUT', url: '/api/settings/briefing' });
    expect(request.request.body).toEqual({ sentenceEnabled: false, pauseHours: 6 });
    request.flush(null, { status: 204, statusText: 'No Content' });
  });
});
