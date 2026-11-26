// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { importProvidersFrom } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TranslateLoader, TranslateModule } from '@ngx-translate/core';
import { DistillTranslateLoader } from '../../../infrastructure/i18n/distill-translate-loader';
import { ShellComponent } from './shell.component';

describe('ShellComponent', () => {
  it('renders header, navigation, the page outlet and footer', () => {
    TestBed.configureTestingModule({
      imports: [ShellComponent],
      providers: [
        provideRouter([]),
        importProvidersFrom(TranslateModule.forRoot({ loader: { provide: TranslateLoader, useClass: DistillTranslateLoader } })),
      ],
    });
    const fixture = TestBed.createComponent(ShellComponent);
    fixture.detectChanges();
    const host = fixture.nativeElement as HTMLElement;

    expect(host.querySelector('app-header')).not.toBeNull();
    expect(host.querySelector('app-nav')).not.toBeNull();
    expect(host.querySelector('main#main-content router-outlet')).not.toBeNull();
    expect(host.querySelector('app-footer')).not.toBeNull();
  });
});
