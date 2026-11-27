// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { ACCOUNT_ICON_KEYS } from '../../../domain/constants/account-icons.constants';
import { AccountIconComponent } from './account-icon.component';

describe('AccountIconComponent', () => {
  const render = (iconKey: string | null, kind: 'Imap' | 'Slack' = 'Imap'): HTMLElement => {
    const fixture = TestBed.createComponent(AccountIconComponent);
    fixture.componentRef.setInput('iconKey', iconKey);
    fixture.componentRef.setInput('kind', kind);
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  };

  it.each(ACCOUNT_ICON_KEYS)('draws %s two-tone or in one piece, hidden from screen readers, in the colour of the theme', (key) => {
    const host = render(key);

    const svg = host.querySelector('svg') as SVGElement;
    expect(svg.getAttribute('data-icon')).toBe(key);
    expect(svg.getAttribute('aria-hidden')).toBe('true');
    expect(svg.getAttribute('fill')).toBe('currentColor');
    expect(svg.querySelectorAll('path, circle').length).toBeGreaterThan(0);
  });

  it('draws the default of the kind when the account has no icon or an unknown one', () => {
    expect(render(null, 'Imap').querySelector('svg')?.getAttribute('data-icon')).toBe('mail-envelope');
    expect(render('rocket', 'Slack').querySelector('svg')?.getAttribute('data-icon')).toBe('chat-dots');
  });

  it('marks the pale part with 30 % opacity', () => {
    const pale = render('mail-unread').querySelector('circle');

    expect(pale?.getAttribute('opacity')).toBe('0.3');
  });
});
