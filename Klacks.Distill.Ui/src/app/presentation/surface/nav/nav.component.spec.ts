// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { importProvidersFrom } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { faInbox, faNoteSticky } from '@fortawesome/free-solid-svg-icons';
import { TranslateLoader, TranslateModule, TranslateService } from '@ngx-translate/core';
import { DistillTranslateLoader } from '../../../infrastructure/i18n/distill-translate-loader';
import { NavItem } from './nav-item.interface';
import { NavComponent } from './nav.component';

const ITEMS: readonly NavItem[] = [
  { id: 'notes', path: 'notes', labelKey: 'common.save', icon: faNoteSticky },
  { id: 'mailboxes', path: 'mailboxes', labelKey: 'common.close', icon: faInbox },
];

describe('NavComponent', () => {
  const create = () => {
    TestBed.configureTestingModule({
      imports: [NavComponent],
      providers: [
        provideRouter([
          { path: 'notes', children: [] },
          { path: 'mailboxes', children: [] },
        ]),
        importProvidersFrom(TranslateModule.forRoot({ loader: { provide: TranslateLoader, useClass: DistillTranslateLoader } })),
      ],
    });
    TestBed.inject(TranslateService).use('en');
    const fixture = TestBed.createComponent(NavComponent);
    fixture.componentRef.setInput('items', ITEMS);
    fixture.detectChanges();
    return { fixture, host: fixture.nativeElement as HTMLElement };
  };

  afterEach(() => {
    document.querySelectorAll('ngb-tooltip-window').forEach((element) => element.remove());
  });

  it('renders one link per item with the translated label as accessible name', () => {
    const { host } = create();

    const links = Array.from(host.querySelectorAll('a'));
    expect(links.map((link) => link.getAttribute('aria-label'))).toEqual(['Save', 'Close']);
    expect(links.map((link) => link.getAttribute('href'))).toEqual(['/notes', '/mailboxes']);
    expect(host.querySelector('nav')?.getAttribute('aria-label')).toBe('Main navigation');
  });

  it('shows the translated label as tooltip', () => {
    const { fixture, host } = create();

    host.querySelector('a')?.dispatchEvent(new Event('mouseenter'));
    fixture.detectChanges();

    expect(document.querySelector('ngb-tooltip-window')?.textContent).toContain('Save');
  });

  it('marks the link of the current page with aria-current', async () => {
    const { fixture, host } = create();

    await TestBed.inject(Router).navigateByUrl('/notes');
    fixture.detectChanges();

    const links = Array.from(host.querySelectorAll('a'));
    expect(links[0].getAttribute('aria-current')).toBe('page');
    expect(links[1].getAttribute('aria-current')).toBeNull();
  });
});
