// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { importProvidersFrom } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TranslateLoader, TranslateModule, TranslateService } from '@ngx-translate/core';
import { SOURCE_CODE_URL } from '../../../domain/constants/source-code.constants';
import { BundledTranslateLoader } from '../../../testing/bundled-translate-loader.testing';
import { ImprintComponent } from './imprint.component';

describe('ImprintComponent', () => {
  const create = (language = 'en'): HTMLElement => {
    TestBed.configureTestingModule({
      imports: [ImprintComponent],
      providers: [
        provideRouter([]),
        importProvidersFrom(TranslateModule.forRoot({ loader: { provide: TranslateLoader, useClass: BundledTranslateLoader } })),
      ],
    });
    TestBed.inject(TranslateService).use(language);
    const fixture = TestBed.createComponent(ImprintComponent);
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  };

  afterEach(() => TestBed.resetTestingModule());

  it('names the publisher with the contact address', () => {
    const host = create('de');

    expect(host.querySelector('h1')?.textContent).toContain('Impressum');
    expect(host.textContent).toContain('Heribert Gasparoli');
    expect(host.textContent).toContain('CH-3097 Liebefeld');
  });

  it('says that Klacks Distill is free software under AGPL-3.0-only, without a commercial licence offer', () => {
    const section = create().querySelector('#imprint-licence') as HTMLElement;

    expect(section.textContent).toContain('Klacks Distill is free software');
    expect(section.textContent).toContain('AGPL-3.0-only');
    expect(section.textContent?.toLowerCase()).not.toContain('commercial');
  });

  it('links to the source code of the running version in a new tab without leaking the opener', () => {
    const link = create().querySelector('#imprint-source-code-link') as HTMLAnchorElement;

    expect(link.getAttribute('href')).toBe(SOURCE_CODE_URL);
    expect(link.getAttribute('target')).toBe('_blank');
    expect(link.getAttribute('rel')).toBe('noopener noreferrer');
  });

  it.each([
    ['#imprint-licence-link', '/licence'],
    ['#imprint-third-party-link', '/licence/third-party'],
    ['#imprint-back-link', '/'],
  ])('links %s to %s inside the app', (selector, path) => {
    const link = create().querySelector(selector) as HTMLAnchorElement;

    expect(link.getAttribute('href')).toBe(path);
    expect(link.getAttribute('target')).toBeNull();
  });
});
