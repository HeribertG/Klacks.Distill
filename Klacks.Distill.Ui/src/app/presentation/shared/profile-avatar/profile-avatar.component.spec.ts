// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ProfilePictureService } from '../../../application/profile/profile-picture.service';
import { NavIconColorService } from '../../icons/nav-icon-color.service';
import { ProfileAvatarComponent } from './profile-avatar.component';

const FIRST = '/api/profile/picture?v=1';
const SECOND = '/api/profile/picture?v=2';

describe('ProfileAvatarComponent', () => {
  const create = (initial: string | null) => {
    const url = signal<string | null>(initial);
    TestBed.configureTestingModule({
      imports: [ProfileAvatarComponent],
      providers: [
        { provide: ProfilePictureService, useValue: { url } },
        { provide: NavIconColorService, useValue: { standardColor: signal('rgb(1, 1, 1)'), selectedColor: signal('rgb(2, 2, 2)') } },
      ],
    });
    const fixture = TestBed.createComponent(ProfileAvatarComponent);
    fixture.detectChanges();
    const host = fixture.nativeElement as HTMLElement;
    return { fixture, host, url, image: () => host.querySelector('img'), icon: () => host.querySelector('app-icon-user svg') };
  };

  afterEach(() => TestBed.resetTestingModule());

  it('shows the user icon at the size of the nav icons while there is no picture', () => {
    const { host, image, icon } = create(null);

    expect(image()).toBeNull();
    expect(icon()?.getAttribute('width')).toBe('24');
    expect(host.querySelector('app-icon-user')).not.toBeNull();
  });

  it('shows the picture as a round image of 40 pixels, as in the sister rail, instead of the icon, with an empty text alternative for the link around it', () => {
    const { image, icon } = create(FIRST);

    expect(icon()).toBeNull();
    expect(image()?.getAttribute('src')).toBe(FIRST);
    expect(image()?.getAttribute('alt')).toBe('');
    expect([image()?.getAttribute('width'), image()?.getAttribute('height')]).toEqual(['40', '40']);
    expect(image()?.classList.contains('avatar')).toBe(true);
  });

  it('takes the sizes and the text alternative given to it (the preview of the profile page)', () => {
    const { fixture, image } = create(FIRST);
    fixture.componentRef.setInput('size', 200);
    fixture.componentRef.setInput('alt', 'Your profile picture');
    fixture.detectChanges();

    expect([image()?.getAttribute('width'), image()?.getAttribute('alt')]).toEqual(['200', 'Your profile picture']);
  });

  it('sizes the icon with iconSize', () => {
    const { fixture, icon } = create(null);
    fixture.componentRef.setInput('iconSize', 96);
    fixture.detectChanges();

    expect(icon()?.getAttribute('width')).toBe('96');
  });

  it('marks the picture with a ring while its page is open, like the nav icons are painted in the selection colour', () => {
    const { fixture, image } = create(FIRST);
    expect(image()?.classList.contains('selected')).toBe(false);

    fixture.componentRef.setInput('selected', true);
    fixture.detectChanges();

    expect(image()?.classList.contains('selected')).toBe(true);
  });

  it('falls back to the icon when the picture cannot be loaded, and tries again for a new address', () => {
    const { fixture, url, image, icon } = create(FIRST);

    image()?.dispatchEvent(new Event('error'));
    fixture.detectChanges();
    expect(image()).toBeNull();
    expect(icon()).not.toBeNull();

    url.set(SECOND);
    fixture.detectChanges();
    expect(image()?.getAttribute('src')).toBe(SECOND);
  });

  it('follows the picture: it appears and disappears with the address', () => {
    const { fixture, url, image } = create(null);

    url.set(FIRST);
    fixture.detectChanges();
    expect(image()).not.toBeNull();

    url.set(null);
    fixture.detectChanges();
    expect(image()).toBeNull();
  });
});
