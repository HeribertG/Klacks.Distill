// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { OwnerNotificationOverview } from '../../domain/models/owner-notifications/owner-notification-overview.interface';
import { ManualWait } from '../../testing/manual-wait.testing';
import { WAIT } from '../polling/wait.token';
import { OwnerNotificationOverviewService } from './owner-notification-overview.service';

const URL = '/api/owner-notifications/open';
const POLL_MS = 60000;

const overview = (count: number): OwnerNotificationOverview => ({
  groups: count === 0 ? [] : [{ kind: 'DeadlineSoon', count, firstDueUtc: '2026-12-03T08:00:00Z', reported: false }],
  channelState: 'Ready',
  telegramConfigured: true,
  securityAlertsReady: true,
  quietNow: false,
  nextAllowedUtc: null,
});

describe('OwnerNotificationOverviewService', () => {
  let http: HttpTestingController;
  let wait: ManualWait;
  let visibility: ReturnType<typeof vi.spyOn>;

  const create = (): OwnerNotificationOverviewService => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), { provide: WAIT, useValue: wait.wait }],
    });
    http = TestBed.inject(HttpTestingController);
    return TestBed.inject(OwnerNotificationOverviewService);
  };

  const setVisibility = (state: 'visible' | 'hidden'): void => {
    visibility.mockReturnValue(state);
  };

  beforeEach(() => {
    wait = new ManualWait();
    visibility = vi.spyOn(document, 'visibilityState', 'get');
    setVisibility('visible');
  });

  afterEach(() => {
    http.verify({ ignoreCancelled: true });
    vi.restoreAllMocks();
  });

  it('reads nothing until the shell starts it, then once at once', () => {
    const service = create();
    http.expectNone(URL);

    service.start();
    http.expectOne(URL).flush(overview(2));

    expect(service.overview()?.groups[0].count).toBe(2);
  });

  it('starts only once', () => {
    const service = create();
    service.start();
    service.start();

    http.expectOne(URL).flush(overview(0));
  });

  it('reads again every minute while the page is visible', () => {
    const service = create();
    service.start();
    http.expectOne(URL).flush(overview(1));
    expect(wait.requested).toEqual([POLL_MS]);

    wait.elapse();
    http.expectOne(URL).flush(overview(3));

    expect(service.overview()?.groups[0].count).toBe(3);
    expect(wait.requested).toEqual([POLL_MS, POLL_MS]);
  });

  it('pauses while the page is hidden and reads at once when it shows again', () => {
    const service = create();
    service.start();
    http.expectOne(URL).flush(overview(1));

    setVisibility('hidden');
    wait.elapse();
    http.expectNone(URL);

    document.dispatchEvent(new Event('visibilitychange'));
    http.expectNone(URL);

    setVisibility('visible');
    document.dispatchEvent(new Event('visibilitychange'));
    http.expectOne(URL).flush(overview(4));

    expect(service.overview()?.groups[0].count).toBe(4);
  });

  it('does not read on a visibility change when it was not paused', () => {
    const service = create();
    service.start();
    http.expectOne(URL).flush(overview(1));

    document.dispatchEvent(new Event('visibilitychange'));

    http.expectNone(URL);
  });

  it('reloads at once after a save and replaces the wait', () => {
    const service = create();
    service.start();
    http.expectOne(URL).flush(overview(1));

    service.reload();
    http.expectOne(URL).flush(overview(2));

    expect(wait.pendingCount).toBe(1);
    expect(service.overview()?.groups[0].count).toBe(2);
  });

  it('keeps the last overview after a failed read and goes on polling', () => {
    const service = create();
    service.start();
    http.expectOne(URL).flush(overview(2));
    wait.elapse();

    http.expectOne(URL).flush(null, { status: 500, statusText: 'Server Error' });

    expect(service.overview()?.groups[0].count).toBe(2);
    expect(wait.pendingCount).toBe(1);
  });

  it('stops polling, drops the overview and ignores an answer on its way, and starts clean again', () => {
    const service = create();
    service.start();
    http.expectOne(URL).flush(overview(2));
    service.reload();

    service.stop();

    expect(service.overview()).toBeNull();
    expect(wait.pendingCount).toBe(0);
    http.expectOne(URL).flush(overview(5));
    expect(service.overview()).toBeNull();

    service.start();
    http.expectOne(URL).flush(overview(1));
    expect(service.overview()?.groups[0].count).toBe(1);
    expect(wait.pendingCount).toBe(1);
  });

  it('does not read on a visibility change after it was stopped', () => {
    const service = create();
    service.start();
    http.expectOne(URL).flush(overview(1));
    setVisibility('hidden');
    wait.elapse();
    service.stop();

    setVisibility('visible');
    document.dispatchEvent(new Event('visibilitychange'));

    http.expectNone(URL);
  });

  it('stops polling when the session ended', () => {
    const service = create();
    service.start();

    http.expectOne(URL).flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(wait.pendingCount).toBe(0);
    service.reload();
    http.expectNone(URL);
  });

  it('begins again when the shell starts it after a new sign-in', () => {
    const service = create();
    service.start();
    http.expectOne(URL).flush(null, { status: 401, statusText: 'Unauthorized' });

    service.start();

    http.expectOne(URL).flush(overview(1));
    expect(service.overview()?.groups[0].count).toBe(1);
  });
});
