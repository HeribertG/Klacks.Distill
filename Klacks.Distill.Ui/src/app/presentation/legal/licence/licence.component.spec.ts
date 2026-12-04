// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { importProvidersFrom } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TranslateLoader, TranslateModule, TranslateService } from '@ngx-translate/core';
import { SOURCE_CODE_URL } from '../../../domain/constants/source-code.constants';
import { BundledTranslateLoader } from '../../../testing/bundled-translate-loader.testing';
import { LicenceComponent } from './licence.component';

describe('LicenceComponent', () => {
  const create = (): HTMLElement => {
    TestBed.configureTestingModule({
      imports: [LicenceComponent],
      providers: [
        provideRouter([]),
        importProvidersFrom(TranslateModule.forRoot({ loader: { provide: TranslateLoader, useClass: BundledTranslateLoader } })),
      ],
    });
    TestBed.inject(TranslateService).use('en');
    const fixture = TestBed.createComponent(LicenceComponent);
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  };

  afterEach(() => TestBed.resetTestingModule());

  it('says that Klacks Distill is free software under AGPL-3.0-only', () => {
    const host = create();

    expect(host.querySelector('h1')?.textContent).toContain('Licence');
    expect(host.textContent).toContain('Klacks Distill is free software');
    expect(host.textContent).toContain('AGPL-3.0-only');
  });

  it('links to the source code (a development build: the repository) in a new tab without leaking the opener', () => {
    const link = create().querySelector('#licence-source-code-link') as HTMLAnchorElement;

    expect(link.getAttribute('href')).toBe(SOURCE_CODE_URL);
    expect(link.getAttribute('target')).toBe('_blank');
    expect(link.getAttribute('rel')).toBe('noopener noreferrer');
  });

  it('links to the full licence text', () => {
    const full = create().querySelector('#licence-full-text-link') as HTMLAnchorElement;

    expect(full.getAttribute('href')).toBe('https://www.gnu.org/licenses/agpl-3.0.html');
    expect(full.getAttribute('rel')).toBe('noopener noreferrer');
  });

  it('links to the page with the licences of the components used, by an absolute path', () => {
    const link = create().querySelector('#licence-third-party-link') as HTMLAnchorElement;

    expect(link.getAttribute('href')).toBe('/licence/third-party');
    expect(link.getAttribute('target')).toBeNull();
  });

  it('offers a way back into the app', () => {
    const back = create().querySelector('#licence-back-link') as HTMLAnchorElement;

    expect(back.getAttribute('href')).toBe('/');
  });
});
