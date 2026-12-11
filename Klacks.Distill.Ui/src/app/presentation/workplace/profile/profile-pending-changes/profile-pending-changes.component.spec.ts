// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { PendingSecurityChanges } from '../../../../domain/models/session/pending-security-changes.interface';
import { settle, textOf } from '../../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../../testing/translation.testing';
import { ProfilePendingChangesComponent } from './profile-pending-changes.component';

const URL = '/api/session/pending-changes';
const CHANGE = { kind: 'PasswordChange', passkeyId: null, requestedUtc: '2026-12-06T08:00:00Z', effectiveUtc: '2026-12-08T08:00:00Z' };

describe('ProfilePendingChangesComponent', () => {
  let fixture: ComponentFixture<ProfilePendingChangesComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;

  const create = async (answer: (request: ReturnType<HttpTestingController['expectOne']>) => void): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [ProfilePendingChangesComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), englishTranslation()],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(ProfilePendingChangesComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
    answer(http.expectOne({ method: 'GET', url: URL }));
    await settle(fixture);
  };

  const withState = (state: PendingSecurityChanges) => (request: ReturnType<HttpTestingController['expectOne']>) => request.flush(state);

  afterEach(() => http.verify());

  it('stays hidden when nothing waits and the session is not restricted', async () => {
    await create(withState({ recoveryRestricted: false, changes: [] }));

    expect(host.classList.contains('d-none')).toBe(true);
    expect(host.querySelector('#profile-pending-changes-container')).toBeNull();
  });

  it('leaves waiting changes to the banner of the shell, so the list and its cancel are not shown twice', async () => {
    await create(withState({ recoveryRestricted: false, changes: [CHANGE] }));

    expect(host.classList.contains('d-none')).toBe(true);
  });

  it('explains the wait to a restricted session while nothing waits, and offers no cancel', async () => {
    await create(withState({ recoveryRestricted: true, changes: [] }));

    expect(textOf(host.querySelector('#profile-pending-changes-hint'))).toContain('48 hours');
    expect(host.querySelector('button')).toBeNull();
  });

  it('says so when the list could not be read', async () => {
    await create((request) => request.flush(null, { status: 500, statusText: 'Error' }));

    expect(host.querySelector('#profile-pending-changes-error')).not.toBeNull();
  });
});
