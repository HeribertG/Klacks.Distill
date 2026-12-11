// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { PendingChangesStateService } from './pending-changes-state.service';

const URL = '/api/session/pending-changes';
const CHANGE = { kind: 'PasswordChange', passkeyId: null, requestedUtc: '2026-12-06T08:00:00Z', effectiveUtc: '2026-12-08T08:00:00Z' };

describe('PendingChangesStateService', () => {
  let service: PendingChangesStateService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(PendingChangesStateService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('knows nothing before the first read', () => {
    expect(service.state()).toBeNull();
    expect(service.changes()).toEqual([]);
    expect(service.restricted()).toBe(false);
  });

  it('keeps the last good answer when a later read fails, and says the read failed', () => {
    service.reload();
    http.expectOne({ method: 'GET', url: URL }).flush({ recoveryRestricted: true, changes: [CHANGE] });
    expect(service.changes()).toEqual([CHANGE]);
    expect(service.restricted()).toBe(true);

    service.reload();
    http.expectOne({ method: 'GET', url: URL }).flush(null, { status: 500, statusText: 'Error' });

    expect(service.loadFailed()).toBe(true);
    expect(service.changes()).toEqual([CHANGE]);
  });

  it('lets a newer read replace one still on its way', () => {
    service.reload();
    service.reload();
    const [first, second] = http.match({ method: 'GET', url: URL });

    expect(first.cancelled).toBe(true);
    second.flush({ recoveryRestricted: false, changes: [] });
    expect(service.state()).toEqual({ recoveryRestricted: false, changes: [] });
  });

  it('cancels with the route of an unrestricted session and reads the list again', () => {
    let done = false;
    service.cancelAll().subscribe(() => (done = true));
    http.expectOne({ method: 'DELETE', url: URL }).flush(null, { status: 204, statusText: 'No Content' });
    http.expectOne({ method: 'GET', url: URL }).flush({ recoveryRestricted: false, changes: [] });

    expect(done).toBe(true);
    expect(service.changes()).toEqual([]);
  });

  it('confirms the notice of what the sign-in cancelled and reads the state again', () => {
    service.reload();
    http.expectOne({ method: 'GET', url: URL }).flush({
      recoveryRestricted: false,
      changes: [],
      cancelledAtSignIn: [{ kind: 'SignIn', requestedUtc: '2026-12-06T08:00:00Z', effectiveUtc: null, cancelledUtc: '2026-12-07T08:00:00Z' }],
    });
    expect(service.cancelledAtSignIn()).toHaveLength(1);

    service.acknowledgeNotice().subscribe();
    http.expectOne({ method: 'DELETE', url: `${URL}/notice` }).flush(null, { status: 204, statusText: 'No Content' });
    http.expectOne({ method: 'GET', url: URL }).flush({ recoveryRestricted: false, changes: [], cancelledAtSignIn: [] });

    expect(service.cancelledAtSignIn()).toEqual([]);
  });

  it('ignores a read still on its way when the state is dropped at the sign-out', () => {
    service.reload();
    const late = http.expectOne({ method: 'GET', url: URL });

    service.clear();

    expect(late.cancelled).toBe(true);
    expect(service.state()).toBeNull();
  });

  it('drops everything at the sign-out', () => {
    service.reload();
    http.expectOne({ method: 'GET', url: URL }).flush(null, { status: 500, statusText: 'Error' });

    service.clear();

    expect(service.state()).toBeNull();
    expect(service.loadFailed()).toBe(false);
  });
});
