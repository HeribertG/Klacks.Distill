// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { importProvidersFrom } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { TranslateLoader, TranslateModule, TranslateService } from '@ngx-translate/core';
import { LanguageService } from '../../../application/preferences/language.service';
import { ThemeService } from '../../../application/preferences/theme.service';
import { StorageKeys } from '../../../domain/constants/storage-keys.constants';
import { DistillTranslateLoader } from '../../../infrastructure/i18n/distill-translate-loader';
import { PreferenceStorageService } from '../../../infrastructure/storage/preference-storage.service';
import { HeaderComponent } from './header.component';

describe('HeaderComponent', () => {
  const create = () => {
    const storage = {
      read: (key: string) => (key === StorageKeys.LANGUAGE ? 'en' : 'light'),
      write: vi.fn(),
    };
    TestBed.configureTestingModule({
      imports: [HeaderComponent],
      providers: [
        { provide: PreferenceStorageService, useValue: storage },
        importProvidersFrom(TranslateModule.forRoot({ loader: { provide: TranslateLoader, useClass: DistillTranslateLoader } })),
      ],
    });
    TestBed.inject(TranslateService).use('en');
    const fixture = TestBed.createComponent(HeaderComponent);
    fixture.detectChanges();
    return { fixture, host: fixture.nativeElement as HTMLElement };
  };

  afterEach(() => {
    vi.restoreAllMocks();
    document.documentElement.removeAttribute('lang');
    document.documentElement.removeAttribute('data-theme');
  });

  it('shows the product name', () => {
    const { host } = create();

    expect(host.querySelector('.product-name')?.textContent).toBe('Klacks Distill');
  });

  it('marks the current language as pressed and switches the language by the buttons', () => {
    const { fixture, host } = create();
    const setLanguage = vi.spyOn(TestBed.inject(LanguageService), 'setLanguage');
    const [german, english] = Array.from(host.querySelectorAll<HTMLButtonElement>('.language-switch button'));

    expect(german.getAttribute('aria-pressed')).toBe('false');
    expect(english.getAttribute('aria-pressed')).toBe('true');
    expect(german.getAttribute('aria-label')).toBe('Deutsch');

    german.click();
    fixture.detectChanges();

    expect(setLanguage).toHaveBeenCalledWith('de');
    expect(german.getAttribute('aria-pressed')).toBe('true');
    expect(english.getAttribute('aria-pressed')).toBe('false');
  });

  it('offers the dark look while light and toggles the theme on click', () => {
    const { fixture, host } = create();
    const toggle = vi.spyOn(TestBed.inject(ThemeService), 'toggle');
    const button = host.querySelector('#header-theme') as HTMLButtonElement;

    expect(button.getAttribute('aria-label')).toBe('Switch to the dark look');

    button.click();
    fixture.detectChanges();

    expect(toggle).toHaveBeenCalledTimes(1);
    expect(button.getAttribute('aria-label')).toBe('Switch to the light look');
  });
});
