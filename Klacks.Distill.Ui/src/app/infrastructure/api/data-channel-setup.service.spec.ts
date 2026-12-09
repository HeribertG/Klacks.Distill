// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { channelSetupOverviewOf } from '../../testing/channel-setup.testing';
import { DataChannelSetupService } from './data-channel-setup.service';

describe('DataChannelSetupService', () => {
  let http: HttpTestingController;
  let service: DataChannelSetupService;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    service = TestBed.inject(DataChannelSetupService);
  });

  afterEach(() => http.verify());

  it('reads the overview', () => {
    const overview = channelSetupOverviewOf({ state: 'Guiding', open: ['Telegram'] });
    let result: unknown = 'none';
    service.overview().subscribe((value) => (result = value));

    http.expectOne({ method: 'GET', url: '/api/channel-setup' }).flush(overview);

    expect(result).toEqual(overview);
  });

  it('claims the self-opening and says whether the page has just started', () => {
    const answer = { claimed: true, overview: channelSetupOverviewOf({ state: 'Choosing', autoOpened: true }) };
    let result: unknown = 'none';
    service.claimAutoOpen(true).subscribe((value) => (result = value));
    service.claimAutoOpen(false).subscribe();

    const atStart = http.expectOne({ method: 'POST', url: '/api/channel-setup/auto-open?atStart=true' });
    expect(atStart.request.body).toBeNull();
    atStart.flush(answer);
    http.expectOne({ method: 'POST', url: '/api/channel-setup/auto-open?atStart=false' }).flush({ claimed: false, overview: null });

    expect(result).toEqual(answer);
  });

  it('posts the chosen kinds', () => {
    let done = false;
    service.choose(['Telegram', 'Mastodon']).subscribe(() => (done = true));

    const request = http.expectOne({ method: 'POST', url: '/api/channel-setup/choose' });
    expect(request.request.body).toEqual({ kinds: ['Telegram', 'Mastodon'] });
    request.flush(null, { status: 204, statusText: 'No Content' });

    expect(done).toBe(true);
  });

  it('skips one kind', () => {
    let done = false;
    service.skip('Telegram').subscribe(() => (done = true));

    const request = http.expectOne({ method: 'POST', url: '/api/channel-setup/skip/Telegram' });
    expect(request.request.body).toBeNull();
    request.flush(null, { status: 204, statusText: 'No Content' });

    expect(done).toBe(true);
  });

  it('postpones and finishes', () => {
    let postponed = false;
    let finished = false;
    service.postpone().subscribe(() => (postponed = true));
    service.finish().subscribe(() => (finished = true));

    const postpone = http.expectOne({ method: 'POST', url: '/api/channel-setup/postpone' });
    const finish = http.expectOne({ method: 'POST', url: '/api/channel-setup/finish' });
    expect(postpone.request.body).toBeNull();
    expect(finish.request.body).toBeNull();
    postpone.flush(null, { status: 204, statusText: 'No Content' });
    finish.flush(null, { status: 204, statusText: 'No Content' });

    expect(postponed).toBe(true);
    expect(finished).toBe(true);
  });
});
