// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { PreferenceStorageService } from '../../../../infrastructure/storage/preference-storage.service';
import { textOf } from '../../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../../testing/translation.testing';
import { SessionService } from '../../../../application/session/session.service';
import { ProfileSecondFactorComponent } from './profile-second-factor.component';

describe('ProfileSecondFactorComponent', () => {
  let http: HttpTestingController;
  let host: HTMLElement;

  const create = (status: object, passkeysEnabled = false): void => {
    TestBed.configureTestingModule({
      imports: [ProfileSecondFactorComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        englishTranslation(),
        { provide: PreferenceStorageService, useValue: { read: () => null, write: vi.fn() } },
      ],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    TestBed.inject(SessionService).passkeysEnabled.set(passkeysEnabled);
    const fixture = TestBed.createComponent(ProfileSecondFactorComponent);
    fixture.detectChanges();
    http.expectOne({ method: 'GET', url: '/api/session/second-factor' }).flush(status);
    fixture.detectChanges();
    host = fixture.nativeElement as HTMLElement;
  };

  afterEach(() => {
    http.verify();
    TestBed.resetTestingModule();
  });

  it('offers to connect an app when none is connected', () => {
    create({ totpEnabled: false, totpEnrolledUtc: null, recoveryCodesLeft: 0, canDisable: true, replaceNeedsCurrentCode: true });

    expect(textOf(host.querySelector('#profile-second-factor-header'))).toBe('Authenticator app');
    expect(textOf(host.querySelector('#profile-second-factor-state'))).toBe('No app connected. You sign in with the password alone.');
    expect(host.querySelector('#profile-second-factor-enable')).not.toBeNull();
    expect(host.querySelector('#profile-second-factor-renew')).toBeNull();
  });

  it('shows the codes left and offers removal only where the API allows it', () => {
    create({ totpEnabled: true, totpEnrolledUtc: '2026-12-05T08:00:00Z', recoveryCodesLeft: 7, canDisable: false, replaceNeedsCurrentCode: true });

    expect(textOf(host.querySelector('#profile-second-factor-codes-left'))).toBe('Unused recovery codes: 7');
    expect(host.querySelector('#profile-second-factor-replace')).not.toBeNull();
    expect(host.querySelector('#profile-second-factor-renew')).not.toBeNull();
    expect(host.querySelector('#profile-second-factor-disable')).toBeNull();
  });

  it('tells an owner of the internet mode without the app that the passkey signs him in, with codes left, renewal and the app offer', () => {
    create({ totpEnabled: false, totpEnrolledUtc: null, recoveryCodesLeft: 9, canDisable: false, replaceNeedsCurrentCode: false, passkeyCount: 1 }, true);

    expect(textOf(host.querySelector('#profile-second-factor-state'))).toBe('No app connected. You sign in with your passkey. You can connect the app as well.');
    expect(textOf(host.querySelector('#profile-second-factor-codes-left'))).toBe('Unused recovery codes: 9');
    expect(host.querySelector('#profile-second-factor-renew')).not.toBeNull();
    expect(host.querySelector('#profile-second-factor-enable')).not.toBeNull();
  });
});
