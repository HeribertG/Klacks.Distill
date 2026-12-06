// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { PreferenceStorageService } from '../../../../infrastructure/storage/preference-storage.service';
import { textOf } from '../../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../../testing/translation.testing';
import { ProfileHomeComponent } from './profile-home.component';

describe('ProfileHomeComponent', () => {
  afterEach(() => TestBed.resetTestingModule());

  it('shows the headline and one row with the eight small tiles (the announced changes hidden while nothing waits), laid out like the profile page of the sister product', () => {
    TestBed.configureTestingModule({
      imports: [ProfileHomeComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([]), englishTranslation(), { provide: PreferenceStorageService, useValue: { read: () => null, write: vi.fn() } }],
    });
    useEnglish();
    const fixture = TestBed.createComponent(ProfileHomeComponent);
    fixture.detectChanges();
    const host = fixture.nativeElement as HTMLElement;

    expect(textOf(host.querySelector('h1#profile-home-headline.container-headline'))).toBe('My Profile');
    const rows = Array.from(host.querySelectorAll('.container-dashboard > .container-profilline'));
    expect(rows.length).toBe(1);
    const tiles = Array.from(rows[0].children);
    expect(tiles.map((tile) => tile.tagName.toLowerCase())).toEqual(['app-profile-custom-setting', 'app-profile-password', 'app-profile-second-factor', 'app-profile-pending-changes', 'app-profile-devices', 'app-profile-sign-ins', 'app-profile-picture', 'app-profile-microphone-test']);
    expect(tiles[0].className).toBe('container-profile-small container-profile-login-margin first border-right-card border-bottom-card');
    expect(tiles[1].className).toBe('container-profile-small container-profile-login-margin border-right-card border-bottom-card');
    expect(tiles[2].className).toBe('container-profile-small container-profile-login-margin border-right-card border-bottom-card');
    expect(tiles[3].className).toBe('container-profile-small container-profile-login-margin border-right-card border-bottom-card d-none');
    expect(tiles[4].className).toBe('container-profile-small container-profile-login-margin border-right-card border-bottom-card');
    expect(tiles[5].className).toBe('container-profile-small container-profile-login-margin border-right-card border-bottom-card');
    expect(tiles[6].className).toBe('container-profile-small container-profile-login-margin border-right-card border-bottom-card');
    expect(tiles[7].className).toBe('container-profile-small container-profile-login-margin border-right-card border-bottom-card');
    expect(host.querySelector('.container-dashboard > .bottom-border-space')).not.toBeNull();
  });
});
