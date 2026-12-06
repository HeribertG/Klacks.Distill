// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { importProvidersFrom } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { TranslateLoader, TranslateModule, TranslateService } from '@ngx-translate/core';
import { BundledTranslateLoader } from '../../../testing/bundled-translate-loader.testing';
import { SimplePaginationComponent } from './simple-pagination.component';

describe('SimplePaginationComponent', () => {
  const create = () => {
    TestBed.configureTestingModule({
      imports: [SimplePaginationComponent],
      providers: [
        importProvidersFrom(TranslateModule.forRoot({ loader: { provide: TranslateLoader, useClass: BundledTranslateLoader } })),
      ],
    });
    TestBed.inject(TranslateService).use('en');
    const fixture = TestBed.createComponent(SimplePaginationComponent);
    fixture.componentRef.setInput('collectionSize', 120);
    fixture.componentRef.setInput('pageSize', 50);
    fixture.detectChanges();
    return { fixture, host: fixture.nativeElement as HTMLElement };
  };

  it('marks the host as inline only for an inline bar, so only the other bars measure their own width to hide the count', () => {
    const { fixture, host } = create();

    expect(host.classList.contains('inline-host')).toBe(false);

    fixture.componentRef.setInput('inline', true);
    fixture.detectChanges();

    expect(host.classList.contains('inline-host')).toBe(true);
  });

  it('hides the count only while it and the page links together do not fit into the width of the bar', async () => {
    const { fixture, host } = create();
    const label = host.querySelector('.entry-info') as HTMLElement;
    const pages = host.querySelector('ngb-pagination') as HTMLElement;
    const setWidths = async (room: number): Promise<void> => {
      Object.defineProperty(host, 'clientWidth', { value: room, configurable: true });
      Object.defineProperty(label, 'offsetWidth', { value: 80, configurable: true });
      Object.defineProperty(pages, 'scrollWidth', { value: 250, configurable: true });
      fixture.detectChanges();
      await fixture.whenStable();
      fixture.detectChanges();
    };

    await setWidths(300);
    expect(label.classList.contains('entry-info-hidden')).toBe(true);

    await setWidths(330);
    expect(label.classList.contains('entry-info-hidden')).toBe(false);
  });

  it('shows the translated label with the total count', () => {
    const { host } = create();

    expect(host.querySelector('.entry-info')?.textContent?.trim()).toBe('Total: 120');
  });

  it('takes no margin of its own when it stands inline, and is a normal bar otherwise', () => {
    const { fixture, host } = create();
    const bar = (): HTMLElement => host.querySelector('.pagination') as HTMLElement;
    expect(bar().classList.contains('inline')).toBe(false);

    fixture.componentRef.setInput('inline', true);
    fixture.detectChanges();

    expect(bar().classList.contains('inline')).toBe(true);
    expect(Array.from(document.querySelectorAll('style')).map((sheet) => sheet.textContent ?? '').join(' ')).toMatch(/\.pagination(?:\[[^\]]*\])?\.inline(?:\[[^\]]*\])?\s*\{[^}]*margin-block:\s*0/);
  });

  it('names the first, previous, next and last links in the language of the app, also after a switch', async () => {
    const { fixture, host } = create();
    const labels = (): (string | null)[] =>
      Array.from(host.querySelectorAll<HTMLElement>('a.page-link'))
        .map((link) => link.getAttribute('aria-label'))
        .filter((label) => label !== null);
    await fixture.whenStable();
    fixture.detectChanges();

    expect(labels()).toEqual(['First page', 'Previous page', 'Next page', 'Last page']);

    TestBed.inject(TranslateService).use('de');
    await fixture.whenStable();
    fixture.detectChanges();
    await fixture.whenStable();

    expect(labels()).toEqual(['Erste Seite', 'Vorherige Seite', 'Nächste Seite', 'Letzte Seite']);
  });

  it('updates the page model and emits pageChange when a page link is clicked', async () => {
    const { fixture, host } = create();
    const emitted = vi.fn();
    fixture.componentInstance.page.subscribe(emitted);
    const links = Array.from(host.querySelectorAll<HTMLElement>('a.page-link'));
    const pageTwo = links.find((link) => link.textContent?.trim() === '2') as HTMLElement;

    pageTwo.click();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(fixture.componentInstance.page()).toBe(2);
    expect(emitted).toHaveBeenCalledWith(2);
  });
});
