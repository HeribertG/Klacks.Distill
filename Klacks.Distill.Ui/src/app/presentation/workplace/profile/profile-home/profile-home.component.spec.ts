// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { SessionService } from '../../../../application/session/session.service';
import { PreferenceStorageService } from '../../../../infrastructure/storage/preference-storage.service';
import { textOf } from '../../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../../testing/translation.testing';
import { ProfileHomeComponent } from './profile-home.component';

const TILE_CLASS = 'container-profile-small container-profile-login-margin border-right-card border-bottom-card';
const FIRST_TILE_CLASS = 'container-profile-small container-profile-login-margin first border-right-card border-bottom-card';

describe('ProfileHomeComponent', () => {
  afterEach(() => TestBed.resetTestingModule());

  const create = (passkeysEnabled = false): HTMLElement => {
    TestBed.configureTestingModule({
      imports: [ProfileHomeComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([]), englishTranslation(), { provide: PreferenceStorageService, useValue: { read: () => null, write: vi.fn() } }],
    });
    useEnglish();
    TestBed.inject(SessionService).passkeysEnabled.set(passkeysEnabled);
    const fixture = TestBed.createComponent(ProfileHomeComponent);
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  };

  const tagsOf = (row: Element | null): string[] => Array.from(row?.children ?? []).map((tile) => tile.tagName.toLowerCase());

  it('shows the headline, the personal tiles in a first row and the security tiles in a second row', () => {
    const host = create();

    expect(textOf(host.querySelector('h1#profile-home-headline.container-headline'))).toBe('My Profile');
    const rows = Array.from(host.querySelectorAll('.container-dashboard > .container-profilline, .container-dashboard > section > .container-profilline'));
    expect(rows.map((row) => row.id)).toEqual(['profile-home-row', 'profile-home-security-row']);
    expect(tagsOf(rows[0])).toEqual(['app-profile-custom-setting', 'app-profile-picture']);
    expect(tagsOf(rows[1])).toEqual(['app-profile-password', 'app-profile-second-factor', 'app-profile-pending-changes', 'app-profile-devices', 'app-profile-sign-ins']);
    expect(Array.from(rows[0].children).map((tile) => tile.className)).toEqual([FIRST_TILE_CLASS, TILE_CLASS]);
    expect(Array.from(rows[1].children).map((tile) => tile.className)).toEqual([FIRST_TILE_CLASS, TILE_CLASS, `${TILE_CLASS} d-none`, TILE_CLASS, TILE_CLASS]);
    expect(host.querySelector('.container-dashboard > .bottom-border-space')).not.toBeNull();
  });

  it('puts the heading "Sign-in and security" between the two rows, as a plain heading that does not collapse', () => {
    const host = create();

    const section = host.querySelector('#profile-home-container > section');
    expect(section?.getAttribute('aria-labelledby')).toBe('profile-home-security-heading');
    const sectionChildren = Array.from(section?.children ?? []).map((child) => child.id);
    expect(sectionChildren).toEqual(['profile-home-security-heading', 'profile-home-security-row']);
    expect(host.querySelector('#profile-home-container > #profile-home-row')).not.toBeNull();
    const heading = host.querySelector('#profile-home-security-heading');
    expect(heading?.tagName).toBe('H2');
    expect(textOf(heading)).toBe('Sign-in and security');
    expect(heading?.querySelector('button')).toBeNull();
    expect(heading?.hasAttribute('aria-expanded')).toBe(false);
  });

  it('puts the passkeys between the second factor and the devices only when the API offers them', () => {
    const host = create(true);

    expect(tagsOf(host.querySelector('#profile-home-security-row'))).toEqual([
      'app-profile-password',
      'app-profile-second-factor',
      'app-profile-passkeys',
      'app-profile-pending-changes',
      'app-profile-devices',
      'app-profile-sign-ins',
    ]);
  });

  it('no longer shows the test of the microphone: it is a card of the section "Speech" of the settings', () => {
    const host = create(true);

    expect(host.querySelector('app-profile-microphone-test, app-speech-microphone-test-card, #profile-microphone-test')).toBeNull();
    expect(Array.from(host.querySelectorAll('.profile-home-row > *')).length).toBe(8);
  });
});
