// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { PendingSecurityChanges } from '../../../../domain/models/session/pending-security-changes.interface';
import { settle, textOf } from '../../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../../testing/translation.testing';
import { recoveryWayInterceptor } from '../../../shared/recovery-way/recovery-way.interceptor';
import { ToastService } from '../../../toast/toast.service';
import { ProfilePendingChangesComponent } from './profile-pending-changes.component';

const URL = '/api/session/pending-changes';
const CHANGE = { kind: 'PasswordChange', passkeyId: null, requestedUtc: '2026-12-06T08:00:00Z', effectiveUtc: '2026-12-08T08:00:00Z' };

describe('ProfilePendingChangesComponent', () => {
  let fixture: ComponentFixture<ProfilePendingChangesComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;

  const create = async (state: PendingSecurityChanges): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [ProfilePendingChangesComponent],
      providers: [provideHttpClient(withInterceptors([recoveryWayInterceptor])), provideHttpClientTesting(), englishTranslation()],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(ProfilePendingChangesComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
    http.expectOne({ method: 'GET', url: URL }).flush(state);
    await settle(fixture);
  };

  afterEach(() => http.verify());

  it('stays hidden when nothing waits and the session is not restricted', async () => {
    await create({ recoveryRestricted: false, changes: [] });

    expect(host.classList.contains('d-none')).toBe(true);
    expect(host.querySelector('#profile-pending-changes-container')).toBeNull();
  });

  it('lists the announced changes and cancels them all from an unrestricted session', async () => {
    await create({ recoveryRestricted: false, changes: [CHANGE] });
    const success = vi.spyOn(TestBed.inject(ToastService), 'showSuccess');

    expect(host.classList.contains('d-none')).toBe(false);
    expect(textOf(host.querySelector('#profile-pending-changes-list'))).toContain('possible from');
    (host.querySelector('#profile-pending-changes-cancel') as HTMLButtonElement).click();
    http.expectOne({ method: 'DELETE', url: URL }).flush(null, { status: 204, statusText: 'No Content' });
    http.expectOne({ method: 'GET', url: URL }).flush({ recoveryRestricted: false, changes: [] });
    await settle(fixture);

    expect(success).toHaveBeenCalledTimes(1);
    expect(host.classList.contains('d-none')).toBe(true);
  });

  it("names from when a passkey added on the recovery way counts as the owner's", async () => {
    await create({ recoveryRestricted: false, changes: [{ ...CHANGE, kind: 'PasskeyAdded', passkeyId: 'b1' }] });

    expect(textOf(host.querySelector('#profile-pending-changes-list'))).toContain('counts as your passkey from');
  });

  it('explains the wait to a restricted session and offers no cancel', async () => {
    await create({ recoveryRestricted: true, changes: [CHANGE] });

    expect(textOf(host.querySelector('#profile-pending-changes-hint'))).toContain('48 hours');
    expect(host.querySelector('#profile-pending-changes-cancel')).toBeNull();
  });
});
