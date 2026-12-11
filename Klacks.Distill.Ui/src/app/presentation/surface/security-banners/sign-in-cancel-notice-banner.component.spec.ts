// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { PendingChangesStateService } from '../../../application/session/pending-changes-state.service';
import { PendingSecurityChanges } from '../../../domain/models/session/pending-security-changes.interface';
import { settle, textOf } from '../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { SignInCancelNoticeBannerComponent } from './sign-in-cancel-notice-banner.component';

const URL = '/api/session/pending-changes';
const NOTICE_URL = '/api/session/pending-changes/notice';
const CANCELLED = {
  kind: 'TotpDisabled',
  requestedUtc: '2026-12-06T08:00:00Z',
  effectiveUtc: '2026-12-08T08:00:00Z',
  cancelledUtc: '2026-12-07T08:00:00Z',
};
const SIGNED_OUT = { kind: 'SignIn', requestedUtc: '2026-12-06T07:55:00Z', effectiveUtc: null, cancelledUtc: '2026-12-07T08:00:00Z' };

describe('SignInCancelNoticeBannerComponent', () => {
  let fixture: ComponentFixture<SignInCancelNoticeBannerComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;

  const create = async (state: PendingSecurityChanges): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [SignInCancelNoticeBannerComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([]), englishTranslation()],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(SignInCancelNoticeBannerComponent);
    host = fixture.nativeElement as HTMLElement;
    TestBed.inject(PendingChangesStateService).reload();
    http.expectOne({ method: 'GET', url: URL }).flush(state);
    await settle(fixture);
  };

  afterEach(() => http.verify());

  it('shows nothing when the sign-in cancelled nothing, also for an older API without the field', async () => {
    await create({ recoveryRestricted: false, changes: [] });

    expect(host.querySelector('#sign-in-cancel-notice')).toBeNull();
  });

  it('names what the sign-in cancelled with when it was announced, warns about the password and links to the profile', async () => {
    await create({ recoveryRestricted: false, changes: [], cancelledAtSignIn: [CANCELLED, SIGNED_OUT] });

    const items = Array.from(host.querySelectorAll('#sign-in-cancel-notice-list li')).map(textOf);
    expect(items).toHaveLength(2);
    expect(items[0]).toContain('announced on');
    expect(items[1]).toContain('Session signed in with a recovery code (signed out)');
    expect(items[1]).toContain('signed in on');
    expect(textOf(host.querySelector('#sign-in-cancel-notice-warning'))).toContain(
      'If these changes were not yours, somebody knows your password.',
    );
    expect(host.querySelector('#sign-in-cancel-notice-profile-link')?.getAttribute('href')).toBe('/profile');
  });

  it('stays until the owner confirms it, then the server forgets it and the notice hides', async () => {
    await create({ recoveryRestricted: false, changes: [], cancelledAtSignIn: [CANCELLED] });

    (host.querySelector('#sign-in-cancel-notice-confirm') as HTMLButtonElement).click();
    http.expectOne({ method: 'DELETE', url: NOTICE_URL }).flush(null, { status: 204, statusText: 'No Content' });
    http.expectOne({ method: 'GET', url: URL }).flush({ recoveryRestricted: false, changes: [], cancelledAtSignIn: [] });
    await settle(fixture);

    expect(host.querySelector('#sign-in-cancel-notice')).toBeNull();
  });

  it('keeps the notice and says so when the confirmation fails', async () => {
    await create({ recoveryRestricted: false, changes: [], cancelledAtSignIn: [CANCELLED] });

    (host.querySelector('#sign-in-cancel-notice-confirm') as HTMLButtonElement).click();
    http.expectOne({ method: 'DELETE', url: NOTICE_URL }).flush(null, { status: 500, statusText: 'Error' });
    await settle(fixture);

    expect(host.querySelector('#sign-in-cancel-notice-error')).not.toBeNull();
    expect(host.querySelector('#sign-in-cancel-notice-list')).not.toBeNull();
  });
});
