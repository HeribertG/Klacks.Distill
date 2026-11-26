// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { importProvidersFrom } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { TranslateLoader, TranslateModule, TranslateService } from '@ngx-translate/core';
import { SOURCE_CODE_URL } from '../../../domain/constants/source-code.constants';
import { DistillTranslateLoader } from '../../../infrastructure/i18n/distill-translate-loader';
import { FooterComponent } from './footer.component';

describe('FooterComponent', () => {
  const create = () => {
    TestBed.configureTestingModule({
      imports: [FooterComponent],
      providers: [
        importProvidersFrom(TranslateModule.forRoot({ loader: { provide: TranslateLoader, useClass: DistillTranslateLoader } })),
      ],
    });
    TestBed.inject(TranslateService).use('en');
    const fixture = TestBed.createComponent(FooterComponent);
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  };

  it('names the licence', () => {
    const host = create();

    expect(host.textContent).toContain('Licence: AGPL-3.0-only');
  });

  it('links to the source code in a new tab without leaking the opener', () => {
    const link = create().querySelector('#footer-source-code-link') as HTMLAnchorElement;

    expect(link.getAttribute('href')).toBe(SOURCE_CODE_URL);
    expect(link.getAttribute('target')).toBe('_blank');
    expect(link.getAttribute('rel')).toBe('noopener noreferrer');
  });

  it('links to the third-party licence file', () => {
    const link = create().querySelector('#footer-third-party-link') as HTMLAnchorElement;

    expect(link.getAttribute('href')).toBe('3rdpartylicenses.txt');
    expect(link.getAttribute('target')).toBe('_blank');
  });
});
