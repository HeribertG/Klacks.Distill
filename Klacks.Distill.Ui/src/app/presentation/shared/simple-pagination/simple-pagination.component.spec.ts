// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { importProvidersFrom } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { TranslateLoader, TranslateModule, TranslateService } from '@ngx-translate/core';
import { DistillTranslateLoader } from '../../../infrastructure/i18n/distill-translate-loader';
import { SimplePaginationComponent } from './simple-pagination.component';

describe('SimplePaginationComponent', () => {
  const create = () => {
    TestBed.configureTestingModule({
      imports: [SimplePaginationComponent],
      providers: [
        importProvidersFrom(TranslateModule.forRoot({ loader: { provide: TranslateLoader, useClass: DistillTranslateLoader } })),
      ],
    });
    TestBed.inject(TranslateService).use('en');
    const fixture = TestBed.createComponent(SimplePaginationComponent);
    fixture.componentRef.setInput('collectionSize', 120);
    fixture.componentRef.setInput('pageSize', 50);
    fixture.detectChanges();
    return { fixture, host: fixture.nativeElement as HTMLElement };
  };

  it('shows the translated label with the total count', () => {
    const { host } = create();

    expect(host.querySelector('.entry-info')?.textContent?.trim()).toBe('Total: 120');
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
