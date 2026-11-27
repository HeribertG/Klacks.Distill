// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { importProvidersFrom } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { TranslateLoader, TranslateModule, TranslateService } from '@ngx-translate/core';
import { StorageKeys } from '../../domain/constants/storage-keys.constants';
import { PreferenceStorageService } from '../../infrastructure/storage/preference-storage.service';
import { BundledTranslateLoader } from '../../testing/bundled-translate-loader.testing';
import { LanguageService } from './language.service';

describe('LanguageService', () => {
  const setup = (stored: string | null, browserLanguage: string) => {
    vi.spyOn(navigator, 'language', 'get').mockReturnValue(browserLanguage);
    const storage = { read: vi.fn().mockReturnValue(stored), write: vi.fn() };
    TestBed.configureTestingModule({
      providers: [
        { provide: PreferenceStorageService, useValue: storage },
        importProvidersFrom(TranslateModule.forRoot({ loader: { provide: TranslateLoader, useClass: BundledTranslateLoader } })),
      ],
    });
    return { storage, service: TestBed.inject(LanguageService), translate: TestBed.inject(TranslateService) };
  };

  afterEach(() => {
    vi.restoreAllMocks();
    document.documentElement.removeAttribute('lang');
    TestBed.resetTestingModule();
  });

  it('prefers a stored German choice over an English browser and sets the lang attribute', () => {
    const { service } = setup('de', 'en-US');

    service.start();

    expect(service.language()).toBe('de');
    expect(document.documentElement.lang).toBe('de');
  });

  it('returns the load of the language file from start, so the app start can wait for it', () => {
    const { service } = setup('de', 'en-US');
    let texts: Record<string, string> | undefined;

    service.start().subscribe((value) => (texts = value as Record<string, string>));

    expect(texts?.['common.save']).toBe('Speichern');
  });

  it('uses German for a German browser when nothing is stored', () => {
    const { service } = setup(null, 'de-CH');

    expect(service.language()).toBe('de');
  });

  it('uses French for a French browser when nothing is stored', () => {
    const { service } = setup(null, 'fr-CH');

    expect(service.language()).toBe('fr');
  });

  it('uses Italian for an Italian browser when nothing is stored', () => {
    const { service } = setup(null, 'it-CH');

    expect(service.language()).toBe('it');
  });

  it('uses English for a browser language outside the four when nothing is stored', () => {
    const { service } = setup(null, 'es-ES');

    expect(service.language()).toBe('en');
  });

  it('loads the French texts for a stored French choice', () => {
    const { service, translate } = setup('fr', 'de-CH');

    service.start();

    expect(document.documentElement.lang).toBe('fr');
    expect(translate.instant('profile.settings.theme')).not.toBe('profile.settings.theme');
  });

  it('ignores a stored value that is not a supported language', () => {
    const { service } = setup('xx', 'de-DE');

    expect(service.language()).toBe('de');
  });

  it('stores the choice, switches the translations and updates the lang attribute on setLanguage', () => {
    const { service, storage, translate } = setup(null, 'de-DE');
    const use = vi.spyOn(translate, 'use');

    service.setLanguage('en');

    expect(storage.write).toHaveBeenCalledWith(StorageKeys.LANGUAGE, 'en');
    expect(StorageKeys.LANGUAGE).toBe('distill.language');
    expect(use).toHaveBeenCalledWith('en');
    expect(service.language()).toBe('en');
    expect(document.documentElement.lang).toBe('en');
  });

  it('falls back to the browser rule when the real storage throws on read', () => {
    vi.spyOn(Storage.prototype, 'getItem').mockImplementation(() => {
      throw new Error('blocked');
    });
    vi.spyOn(navigator, 'language', 'get').mockReturnValue('de-AT');
    TestBed.configureTestingModule({
      providers: [
        importProvidersFrom(TranslateModule.forRoot({ loader: { provide: TranslateLoader, useClass: BundledTranslateLoader } })),
      ],
    });

    const service = TestBed.inject(LanguageService);

    expect(service.language()).toBe('de');
  });
});
