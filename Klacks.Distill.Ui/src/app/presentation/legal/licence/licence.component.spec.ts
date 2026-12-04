// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { importProvidersFrom } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { provideRouter } from '@angular/router';
import { TranslateLoader, TranslateModule, TranslateService } from '@ngx-translate/core';
import { SOURCE_CODE_URL } from '../../../domain/constants/source-code.constants';
import { BundledTranslateLoader } from '../../../testing/bundled-translate-loader.testing';
import { modalAccessibleName, noAnimationProvider, renderAll } from '../../../testing/real-modal.testing';
import { LicenceComponent } from './licence.component';

describe('LicenceComponent', () => {
  let fixture: ComponentFixture<LicenceComponent>;

  const create = (): HTMLElement => {
    TestBed.configureTestingModule({
      imports: [LicenceComponent],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        noAnimationProvider,
        importProvidersFrom(TranslateModule.forRoot({ loader: { provide: TranslateLoader, useClass: BundledTranslateLoader } })),
      ],
    });
    TestBed.inject(TranslateService).use('en');
    fixture = TestBed.createComponent(LicenceComponent);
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

  it('opens the licences of the components used in a dialog, starting with the web interface', async () => {
    const host = create();

    (host.querySelector('#licence-third-party-link') as HTMLButtonElement).click();
    await renderAll(fixture);

    expect(modalAccessibleName()).toBe('Licences of the components used');
    TestBed.inject(HttpTestingController).expectOne('/assets/licences/web.txt').flush('web');
    TestBed.inject(NgbModal).dismissAll();
  });

  it('offers a way back into the app', () => {
    const back = create().querySelector('#licence-back-link') as HTMLAnchorElement;

    expect(back.getAttribute('href')).toBe('/');
  });
});
