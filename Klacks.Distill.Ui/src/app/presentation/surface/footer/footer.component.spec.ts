// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { importProvidersFrom } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { TranslateLoader, TranslateModule, TranslateService } from '@ngx-translate/core';
import { provideRouter } from '@angular/router';
import { SOURCE_CODE_URL } from '../../../domain/constants/source-code.constants';
import { BundledTranslateLoader } from '../../../testing/bundled-translate-loader.testing';
import { FooterComponent } from './footer.component';

describe('FooterComponent', () => {
  const create = () => {
    TestBed.configureTestingModule({
      imports: [FooterComponent],
      providers: [
        provideRouter([]),
        importProvidersFrom(TranslateModule.forRoot({ loader: { provide: TranslateLoader, useClass: BundledTranslateLoader } })),
      ],
    });
    TestBed.inject(TranslateService).use('en');
    const fixture = TestBed.createComponent(FooterComponent);
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  };

  it.each([
    ['#footer-imprint-link', 'Legal notice', '/imprint'],
    ['#footer-privacy-link', 'Privacy', '/privacy'],
  ])('shows %s as a link to a page inside the app', (selector, text, path) => {
    const link = create().querySelector(selector) as HTMLAnchorElement;

    expect(link.textContent).toContain(text);
    expect(link.getAttribute('href')).toBe(path);
    expect(link.getAttribute('target')).toBeNull();
  });

  it('links to the source code in a new tab without leaking the opener', () => {
    const link = create().querySelector('#footer-source-code-link') as HTMLAnchorElement;

    expect(link.textContent).toContain('Source code (AGPL-3.0)');
    expect(link.getAttribute('href')).toBe(SOURCE_CODE_URL);
    expect(link.getAttribute('target')).toBe('_blank');
    expect(link.getAttribute('rel')).toBe('noopener noreferrer');
  });
});
