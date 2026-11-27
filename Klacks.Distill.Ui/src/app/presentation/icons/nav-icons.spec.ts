// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { signal, Type } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { IconAddressBookComponent } from './icon-address-book.component';
import { IconClipboardListComponent } from './icon-clipboard-list.component';
import { IconMailComponent } from './icon-mail.component';
import { IconRefreshComponent } from './icon-refresh.component';
import { IconSettingComponent } from './icon-setting.component';
import { IconUserComponent } from './icon-user.component';
import { NavIconColorService } from './nav-icon-color.service';
import { NavIcon } from './nav-icon.interface';

const STANDARD = 'rgb(128, 128, 128)';
const SELECTED = 'rgb(0, 128, 0)';

const ICONS: readonly (readonly [string, Type<NavIcon>])[] = [
  ['user', IconUserComponent],
  ['clipboard list', IconClipboardListComponent],
  ['mail', IconMailComponent],
  ['address book', IconAddressBookComponent],
  ['setting', IconSettingComponent],
  ['refresh', IconRefreshComponent],
];

describe('nav icons', () => {
  const create = (icon: Type<NavIcon>) => {
    TestBed.configureTestingModule({
      imports: [icon],
      providers: [{ provide: NavIconColorService, useValue: { standardColor: signal(STANDARD), selectedColor: signal(SELECTED) } }],
    });
    const fixture = TestBed.createComponent(icon);
    fixture.detectChanges();
    return { fixture, svg: (fixture.nativeElement as HTMLElement).querySelector('svg') };
  };

  it.each(ICONS)('%s: drawn, hidden from screen readers, standard colour, selection colour while its page is open', (_name, icon) => {
    const { fixture, svg } = create(icon);

    expect(svg?.querySelector('path, rect, polyline')).not.toBeNull();
    expect(svg?.getAttribute('aria-hidden')).toBe('true');
    expect(svg?.style.color).toBe(STANDARD);

    fixture.componentRef.setInput('selected', true);
    fixture.detectChanges();
    expect(svg?.style.color).toBe(SELECTED);

    fixture.componentRef.setInput('selected', false);
    fixture.detectChanges();
    expect(svg?.style.color).toBe(STANDARD);
  });

  it('keeps the two tones of the sister product: the user icon has a pale head and a full body', () => {
    const { svg } = create(IconUserComponent);

    expect(Array.from(svg?.querySelectorAll('path') ?? []).map((path) => path.getAttribute('opacity'))).toEqual(['0.3', null]);
  });
});
