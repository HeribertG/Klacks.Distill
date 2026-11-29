// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { importProvidersFrom, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { provideRouter, Router } from '@angular/router';
import { TranslateLoader, TranslateModule, TranslateService } from '@ngx-translate/core';
import { ProfilePictureService } from '../../../application/profile/profile-picture.service';
import { BundledTranslateLoader } from '../../../testing/bundled-translate-loader.testing';
import { IconNotesComponent } from '../../icons/icon-notes.component';
import { IconTrayComponent } from '../../icons/icon-tray.component';
import { IconUserComponent } from '../../icons/icon-user.component';
import { ProfileAvatarComponent } from '../../shared/profile-avatar/profile-avatar.component';
import { NAV_BOTTOM_ITEMS } from './nav-items.constants';
import { NavItem } from './nav-item.interface';
import { NavComponent } from './nav.component';

const ITEMS: readonly NavItem[] = [
  { id: 'notes', path: 'notes', labelKey: 'common.save', icon: IconNotesComponent },
  { id: 'messages', path: 'messages', labelKey: 'common.close', icon: IconTrayComponent },
];
const BOTTOM_ITEMS: readonly NavItem[] = [{ id: 'profile', path: 'profile', labelKey: 'nav.profile', icon: IconUserComponent }];

describe('NavComponent', () => {
  const create = (bottomItems?: readonly NavItem[], pictureUrl?: string | null) => {
    TestBed.configureTestingModule({
      imports: [NavComponent],
      providers: [
        ...(pictureUrl === undefined ? [] : [{ provide: ProfilePictureService, useValue: { url: signal(pictureUrl) } }]),
        provideRouter([
          { path: 'notes', children: [] },
          { path: 'messages', children: [] },
          { path: 'profile', children: [] },
        ]),
        importProvidersFrom(TranslateModule.forRoot({ loader: { provide: TranslateLoader, useClass: BundledTranslateLoader } })),
      ],
    });
    TestBed.inject(TranslateService).use('en');
    const fixture = TestBed.createComponent(NavComponent);
    fixture.componentRef.setInput('items', ITEMS);
    if (bottomItems) fixture.componentRef.setInput('bottomItems', bottomItems);
    fixture.detectChanges();
    return { fixture, host: fixture.nativeElement as HTMLElement };
  };

  afterEach(() => {
    document.querySelectorAll('ngb-tooltip-window').forEach((element) => element.remove());
  });

  it('renders one link per item with the translated label as accessible name, and an empty bottom group by default', () => {
    const { host } = create();

    const links = Array.from(host.querySelectorAll('.nav-main a'));
    expect(links.map((link) => link.getAttribute('aria-label'))).toEqual(['Save', 'Close']);
    expect(links.map((link) => link.getAttribute('href'))).toEqual(['/notes', '/messages']);
    expect(host.querySelectorAll('.nav-bottom a').length).toBe(0);
    expect(host.querySelector('nav')?.getAttribute('aria-label')).toBe('Main navigation');
  });

  it('puts the bottom items into their own group after the pages, at the foot of the rail', () => {
    const { host } = create(BOTTOM_ITEMS);

    const bottom = Array.from(host.querySelectorAll<HTMLAnchorElement>('nav > .nav-bottom a'));
    expect(bottom.map((link) => link.getAttribute('href'))).toEqual(['/profile']);
    expect(bottom[0].id).toBe('nav-profile');
    expect(bottom[0].getAttribute('aria-label')).toBe('My Profile');
    expect(Array.from(host.querySelector('nav')?.children ?? []).map((group) => group.className)).toEqual(['nav-main', 'nav-bottom']);
  });

  it('shows the translated label as tooltip', () => {
    const { fixture, host } = create();

    host.querySelector('a')?.dispatchEvent(new Event('mouseenter'));
    fixture.detectChanges();

    expect(document.querySelector('ngb-tooltip-window')?.textContent).toContain('Save');
  });

  it('marks the link of the current page with aria-current, also in the bottom group', async () => {
    const { fixture, host } = create(BOTTOM_ITEMS);

    await TestBed.inject(Router).navigateByUrl('/profile');
    fixture.detectChanges();

    const main = Array.from(host.querySelectorAll('.nav-main a'));
    expect(main.map((link) => link.getAttribute('aria-current'))).toEqual([null, null]);
    expect(host.querySelector('.nav-bottom a')?.getAttribute('aria-current')).toBe('page');
  });

  it('shows the icon of each page and selects only the icon of the open page, following the route', async () => {
    const { fixture, host } = create(BOTTOM_ITEMS);
    const selected = () =>
      [IconNotesComponent, IconTrayComponent, IconUserComponent].map(
        (icon) => (fixture.debugElement.query(By.directive(icon)).componentInstance as { selected: () => boolean }).selected(),
      );

    expect(host.querySelector('#nav-notes app-icon-notes svg')).not.toBeNull();
    expect(host.querySelector('#nav-messages app-icon-tray svg')).not.toBeNull();
    expect(host.querySelector('#nav-profile app-icon-user svg')).not.toBeNull();

    await TestBed.inject(Router).navigateByUrl('/messages');
    fixture.detectChanges();
    expect(selected()).toEqual([false, true, false]);

    await TestBed.inject(Router).navigateByUrl('/profile');
    fixture.detectChanges();
    expect(selected()).toEqual([false, false, true]);
  });

  describe('profile link', () => {
    it('is the first link of the bottom group of the real rail and shows the user icon while there is no picture', () => {
      const { host } = create(NAV_BOTTOM_ITEMS, null);

      const profile = host.querySelector('#nav-profile');
      expect(NAV_BOTTOM_ITEMS[0].icon).toBe(ProfileAvatarComponent);
      expect(profile?.querySelector('app-icon-user svg')).not.toBeNull();
      expect(profile?.querySelector('img')).toBeNull();
    });

    it('shows the round picture instead of the user icon and keeps its name My Profile', () => {
      const { host } = create(NAV_BOTTOM_ITEMS, '/api/profile/picture?v=3');

      const profile = host.querySelector('#nav-profile');
      expect(profile?.querySelector('app-icon-user')).toBeNull();
      expect(profile?.querySelector('img')?.getAttribute('src')).toBe('/api/profile/picture?v=3');
      expect(profile?.querySelector('img')?.getAttribute('alt')).toBe('');
      expect(profile?.getAttribute('aria-label')).toBe('My Profile');
      expect(profile?.getAttribute('href')).toBe('/profile');
    });

    it('rings the picture while the profile page is open, like the icons take the selection colour', async () => {
      const { fixture, host } = create(NAV_BOTTOM_ITEMS, '/api/profile/picture?v=3');
      expect(host.querySelector('#nav-profile img')?.classList.contains('selected')).toBe(false);

      await TestBed.inject(Router).navigateByUrl('/profile');
      fixture.detectChanges();

      expect(host.querySelector('#nav-profile img')?.classList.contains('selected')).toBe(true);
    });
  });
});
