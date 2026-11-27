// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpClient, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { DistillTranslateLoader } from './distill-translate-loader';

describe('DistillTranslateLoader', () => {
  const setup = (buildKey: string) => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    return { loader: new DistillTranslateLoader(TestBed.inject(HttpClient), buildKey), http: TestBed.inject(HttpTestingController) };
  };

  const load = (loader: DistillTranslateLoader, language: string): (() => Record<string, string> | undefined) => {
    let texts: Record<string, string> | undefined;
    loader.getTranslation(language).subscribe((value) => (texts = value));
    return () => texts;
  };

  afterEach(() => {
    TestBed.inject(HttpTestingController).verify();
    TestBed.resetTestingModule();
  });

  it('fetches only the file of the chosen core language, with the build key', () => {
    const { loader, http } = setup('dev');

    const texts = load(loader, 'de');
    http.expectOne('./assets/i18n/de.json?v=dev').flush({ 'common.save': 'Speichern' });

    expect(texts()).toEqual({ 'common.save': 'Speichern' });
  });

  it('encodes the build key into the query', () => {
    const { loader, http } = setup('a1 b/2');

    load(loader, 'en');

    http.expectOne('./assets/i18n/en.json?v=a1%20b%2F2').flush({});
  });

  it('fetches English for a language outside the core set', () => {
    const { loader, http } = setup('dev');

    load(loader, 'es');

    http.expectOne('./assets/i18n/en.json?v=dev').flush({});
  });

  it('gives an empty catalogue when the file cannot be loaded, so the app still starts', () => {
    const { loader, http } = setup('dev');

    const texts = load(loader, 'de');
    http.expectOne('./assets/i18n/de.json?v=dev').flush('', { status: 404, statusText: 'Not Found' });

    expect(texts()).toEqual({});
  });

  it('warns with the name of the language file when it cannot be loaded', () => {
    const warn = vi.spyOn(console, 'warn').mockImplementation(() => undefined);
    const { loader, http } = setup('dev');

    load(loader, 'de');
    http.expectOne('./assets/i18n/de.json?v=dev').flush('', { status: 404, statusText: 'Not Found' });

    expect(warn).toHaveBeenCalledTimes(1);
    expect(String(warn.mock.calls[0][0])).toContain('de.json');
    warn.mockRestore();
  });
});
