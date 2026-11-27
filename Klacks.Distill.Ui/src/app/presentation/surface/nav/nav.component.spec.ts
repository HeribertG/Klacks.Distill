// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { importProvidersFrom } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { provideRouter, Router } from '@angular/router';
import { TranslateLoader, TranslateModule, TranslateService } from '@ngx-translate/core';
import { BundledTranslateLoader } from '../../../testing/bundled-translate-loader.testing';
import { IconAddressBookComponent } from '../../icons/icon-address-book.component';
import { IconClipboardListComponent } from '../../icons/icon-clipboard-list.component';
import { IconUserComponent } from '../../icons/icon-user.component';
import { NavItem } from './nav-item.interface';
import { NavComponent } from './nav.component';

const ITEMS: readonly NavItem[] = [
  { id: 'notes', path: 'notes', labelKey: 'common.save', icon: IconClipboardListComponent },
  { id: 'mailboxes', path: 'mailboxes', labelKey: 'common.close', icon: IconAddressBookComponent },
];
const BOTTOM_ITEMS: readonly NavItem[] = [{ id: 'profile', path: 'profile', labelKey: 'nav.profile', icon: IconUserComponent }];

describe('NavComponent', () => {
  const create = (bottomItems?: readonly NavItem[]) => {
    TestBed.configureTestingModule({
      imports: [NavComponent],
      providers: [
        provideRouter([
          { path: 'notes', children: [] },
          { path: 'mailboxes', children: [] },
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
    expect(links.map((link) => link.getAttribute('href'))).toEqual(['/notes', '/mailboxes']);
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
      [IconClipboardListComponent, IconAddressBookComponent, IconUserComponent].map(
        (icon) => (fixture.debugElement.query(By.directive(icon)).componentInstance as { selected: () => boolean }).selected(),
      );

    expect(host.querySelector('#nav-notes app-icon-clipboard-list svg')).not.toBeNull();
    expect(host.querySelector('#nav-mailboxes app-icon-address-book svg')).not.toBeNull();
    expect(host.querySelector('#nav-profile app-icon-user svg')).not.toBeNull();

    await TestBed.inject(Router).navigateByUrl('/mailboxes');
    fixture.detectChanges();
    expect(selected()).toEqual([false, true, false]);

    await TestBed.inject(Router).navigateByUrl('/profile');
    fixture.detectChanges();
    expect(selected()).toEqual([false, false, true]);
  });
});
