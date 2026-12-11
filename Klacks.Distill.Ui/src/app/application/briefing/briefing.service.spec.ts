// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { DOCUMENT } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { BriefingAnswer } from '../../domain/models/briefing/briefing-answer.interface';
import { BriefingService } from './briefing.service';

const ANSWER: BriefingAnswer = {
  offered: true,
  sinceUtc: '2026-12-11T08:00:00Z',
  untilUtc: '2026-12-11T13:00:00Z',
  newCount: 1,
  points: [],
  pauseHours: 3,
};

describe('BriefingService', () => {
  let service: BriefingService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(BriefingService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    vi.restoreAllMocks();
    service.stop();
    http.verify();
  });

  it('reads the briefing on start and shows the banner only when the server offers it', () => {
    service.start();
    http.expectOne('/api/briefing').flush(ANSWER);

    expect(service.bannerShown()).toBe(true);

    service.reload();
    http.expectOne('/api/briefing').flush({ ...ANSWER, offered: false });
    expect(service.bannerShown()).toBe(false);
  });

  it('reads again when the page shows again after it was hidden, and not before start', () => {
    const document = TestBed.inject(DOCUMENT);
    vi.spyOn(document, 'visibilityState', 'get').mockReturnValue('visible');
    document.dispatchEvent(new Event('visibilitychange'));
    http.expectNone('/api/briefing');

    service.start();
    http.expectOne('/api/briefing').flush(ANSWER);
    document.dispatchEvent(new Event('visibilitychange'));
    http.expectOne('/api/briefing').flush(ANSWER);
  });

  it('opens the panel with a fresh read and hides the banner while it is open', () => {
    service.start();
    http.expectOne('/api/briefing').flush(ANSWER);

    service.openPanel();
    http.expectOne('/api/briefing').flush(ANSWER);

    expect(service.panelOpen()).toBe(true);
    expect(service.bannerShown()).toBe(false);
  });

  it('sends "seen" with the end of the shown window, closes everything and reads again', () => {
    service.start();
    http.expectOne('/api/briefing').flush(ANSWER);
    service.openPanel();
    http.expectOne('/api/briefing').flush(ANSWER);

    service.markSeen();
    const seen = http.expectOne({ method: 'POST', url: '/api/briefing/seen' });
    expect(seen.request.body).toEqual({ untilUtc: ANSWER.untilUtc });
    seen.flush(null, { status: 204, statusText: 'No Content' });

    expect(service.panelOpen()).toBe(false);
    http.expectOne('/api/briefing').flush({ ...ANSWER, offered: false, newCount: 0 });
    expect(service.bannerShown()).toBe(false);
  });

  it('keeps the panel and names the failure when "seen" is refused', () => {
    service.start();
    http.expectOne('/api/briefing').flush(ANSWER);
    service.openPanel();
    http.expectOne('/api/briefing').flush(ANSWER);

    service.markSeen();
    http.expectOne('/api/briefing/seen').flush(null, { status: 500, statusText: 'Error' });

    expect(service.panelOpen()).toBe(true);
    expect(service.errorKey()).toBe('notes.briefing.error.seen');
  });

  it('puts the banner aside without "seen" until the next read', () => {
    service.start();
    http.expectOne('/api/briefing').flush(ANSWER);

    service.putAside();
    expect(service.bannerShown()).toBe(false);

    service.reload();
    http.expectOne('/api/briefing').flush(ANSWER);
    expect(service.bannerShown()).toBe(true);
  });

  it('keeps the last answer when a read fails', () => {
    service.start();
    http.expectOne('/api/briefing').flush(ANSWER);

    service.reload();
    http.expectOne('/api/briefing').flush(null, { status: 503, statusText: 'Unavailable' });

    expect(service.answer()).toEqual(ANSWER);
    expect(service.readErrorKey()).not.toBeNull();

    service.reload();
    http.expectOne('/api/briefing').flush(ANSWER);
    expect(service.readErrorKey()).toBeNull();
  });

  it('names a failed first read instead of loading for ever', () => {
    service.start();
    http.expectOne('/api/briefing').flush(null, { status: 503, statusText: 'Unavailable' });

    expect(service.answer()).toBeNull();
    expect(service.readErrorKey()).not.toBeNull();
  });

  it('ignores the answer of a "seen" that was on its way when the shell ended', () => {
    service.start();
    http.expectOne('/api/briefing').flush(ANSWER);

    service.markSeen();
    const seen = http.expectOne('/api/briefing/seen');
    service.stop();
    seen.flush(null, { status: 204, statusText: 'No Content' });

    http.expectNone('/api/briefing');
    expect(service.busy()).toBe(false);
    expect(service.bannerShown()).toBe(false);
  });
});
