// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal, WritableSignal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { OwnerNotificationOverviewService } from '../../../application/owner-notifications/owner-notification-overview.service';
import { PendingChangesStateService } from '../../../application/session/pending-changes-state.service';
import { OwnerNotificationOverview } from '../../../domain/models/owner-notifications/owner-notification-overview.interface';
import { PendingSecurityChanges } from '../../../domain/models/session/pending-security-changes.interface';
import { settle, textOf } from '../../../testing/dom.testing';
import { ownerNotificationOverviewOf } from '../../../testing/owner-notifications.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { recoveryWayInterceptor } from '../../shared/recovery-way/recovery-way.interceptor';
import { ToastService } from '../../toast/toast.service';
import { AnnouncedChangesBannerComponent } from './announced-changes-banner.component';

const URL = '/api/session/pending-changes';
const CHANGE = { kind: 'PasswordChange', passkeyId: null, requestedUtc: '2026-12-06T08:00:00Z', effectiveUtc: '2026-12-08T08:00:00Z' };

describe('AnnouncedChangesBannerComponent', () => {
  let fixture: ComponentFixture<AnnouncedChangesBannerComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let overview: WritableSignal<OwnerNotificationOverview | null>;

  const create = async (state: PendingSecurityChanges): Promise<void> => {
    overview = signal<OwnerNotificationOverview | null>(null);
    TestBed.configureTestingModule({
      imports: [AnnouncedChangesBannerComponent],
      providers: [
        provideHttpClient(withInterceptors([recoveryWayInterceptor])),
        provideHttpClientTesting(),
        englishTranslation(),
        { provide: OwnerNotificationOverviewService, useValue: { overview } },
      ],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(AnnouncedChangesBannerComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
    http.expectOne({ method: 'GET', url: URL }).flush(state);
    await settle(fixture);
  };

  afterEach(() => http.verify());

  it('shows nothing while no change waits', async () => {
    await create({ recoveryRestricted: false, changes: [] });

    expect(host.querySelector('#announced-changes-banner')).toBeNull();
  });

  it('lists each change with when it was announced and when it may be done, and offers "That was not me" to an unrestricted session', async () => {
    await create({ recoveryRestricted: false, changes: [CHANGE, { ...CHANGE, kind: 'PasskeyAdded', passkeyId: 'b1' }] });

    const items = Array.from(host.querySelectorAll('#announced-changes-banner-list li')).map(textOf);
    expect(items).toHaveLength(2);
    expect(items[0]).toContain('announced on');
    expect(items[0]).toContain('possible from');
    expect(items[1]).toContain('counts as your passkey from');
    expect(textOf(host.querySelector('#announced-changes-banner-cancel'))).toBe('That was not me, cancel all');
  });

  it('cancels every change with the cancel of the API, says so and hides once the list is empty', async () => {
    await create({ recoveryRestricted: false, changes: [CHANGE] });
    const success = vi.spyOn(TestBed.inject(ToastService), 'showSuccess');

    (host.querySelector('#announced-changes-banner-cancel') as HTMLButtonElement).click();
    http.expectOne({ method: 'DELETE', url: URL }).flush(null, { status: 204, statusText: 'No Content' });
    http.expectOne({ method: 'GET', url: URL }).flush({ recoveryRestricted: false, changes: [] });
    await settle(fixture);

    expect(success).toHaveBeenCalledTimes(1);
    expect(host.querySelector('#announced-changes-banner')).toBeNull();
  });

  it('says so when the cancel fails and keeps the list', async () => {
    await create({ recoveryRestricted: false, changes: [CHANGE] });

    (host.querySelector('#announced-changes-banner-cancel') as HTMLButtonElement).click();
    http.expectOne({ method: 'DELETE', url: URL }).flush(null, { status: 500, statusText: 'Error' });
    await settle(fixture);

    expect(host.querySelector('#announced-changes-banner-error')).not.toBeNull();
    expect(host.querySelector('#announced-changes-banner-list')).not.toBeNull();
  });

  it('shows the list to a restricted session with the way to cancel, but no button', async () => {
    await create({ recoveryRestricted: true, changes: [CHANGE] });

    expect(textOf(host.querySelector('#announced-changes-banner-hint'))).toContain('48 hours');
    expect(host.querySelector('#announced-changes-banner-cancel')).toBeNull();
  });

  it('reads the list again whenever the bell reads its overview, so an open session sees a later announcement', async () => {
    await create({ recoveryRestricted: false, changes: [] });

    overview.set(ownerNotificationOverviewOf());
    await settle(fixture);
    http.expectOne({ method: 'GET', url: URL }).flush({ recoveryRestricted: false, changes: [CHANGE] });
    await settle(fixture);

    expect(host.querySelector('#announced-changes-banner')).not.toBeNull();
  });

  it('drops the shared state when the frame ends', async () => {
    await create({ recoveryRestricted: false, changes: [CHANGE] });

    fixture.destroy();

    expect(TestBed.inject(PendingChangesStateService).state()).toBeNull();
  });
});
