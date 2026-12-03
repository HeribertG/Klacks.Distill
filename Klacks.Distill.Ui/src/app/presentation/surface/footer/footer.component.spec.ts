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

  it('names the licence and links it to the licence page inside the app', () => {
    const link = create().querySelector('#footer-licence-link') as HTMLAnchorElement;

    expect(link.textContent).toContain('Licence: AGPL-3.0-only');
    expect(link.getAttribute('href')).toBe('/licence');
    expect(link.getAttribute('target')).toBeNull();
  });

  it('links to the source code in a new tab without leaking the opener', () => {
    const link = create().querySelector('#footer-source-code-link') as HTMLAnchorElement;

    expect(link.getAttribute('href')).toBe(SOURCE_CODE_URL);
    expect(link.getAttribute('target')).toBe('_blank');
    expect(link.getAttribute('rel')).toBe('noopener noreferrer');
  });

  it('links to the third-party licence file by an absolute path, so a deep route does not break it', () => {
    const link = create().querySelector('#footer-third-party-link') as HTMLAnchorElement;

    expect(link.getAttribute('href')).toBe('/3rdpartylicenses.txt');
    expect(link.getAttribute('target')).toBe('_blank');
  });
});
