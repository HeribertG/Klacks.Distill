// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { importProvidersFrom } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateLoader, TranslateModule, TranslateService } from '@ngx-translate/core';
import { provideRouter } from '@angular/router';
import { SOURCE_CODE_URL } from '../../../domain/constants/source-code.constants';
import { BundledTranslateLoader } from '../../../testing/bundled-translate-loader.testing';
import { modalAccessibleName, noAnimationProvider, renderAll } from '../../../testing/real-modal.testing';
import { FooterComponent } from './footer.component';

describe('FooterComponent', () => {
  let fixture: ComponentFixture<FooterComponent>;

  const create = () => {
    TestBed.configureTestingModule({
      imports: [FooterComponent],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        noAnimationProvider,
        importProvidersFrom(TranslateModule.forRoot({ loader: { provide: TranslateLoader, useClass: BundledTranslateLoader } })),
      ],
    });
    TestBed.inject(TranslateService).use('en');
    fixture = TestBed.createComponent(FooterComponent);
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

  it('opens the licences of the components used in a dialog, starting with the web interface', async () => {
    const host = create();

    (host.querySelector('#footer-third-party-link') as HTMLButtonElement).click();
    await renderAll(fixture);

    expect(modalAccessibleName()).toBe('Licences of the components used');
    TestBed.inject(HttpTestingController).expectOne('/assets/licences/web.txt').flush('web');
    TestBed.inject(NgbModal).dismissAll();
  });
});
