// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { settingsOf } from '../../testing/ai-settings.testing';
import { NoteLanguageSyncService } from './note-language-sync.service';

const SETTINGS_URL = '/api/settings';
const ERROR_KEY = 'profile.settings.note-language-error';
const NO_CONTENT = { status: 204, statusText: 'No Content' };

describe('NoteLanguageSyncService', () => {
  let http: HttpTestingController;
  let service: NoteLanguageSyncService;
  let result: string | null | undefined;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    service = TestBed.inject(NoteLanguageSyncService);
    result = undefined;
  });

  afterEach(() => http.verify());

  const follow = (language: 'de' | 'en' | 'fr' | 'it'): void => {
    service.follow(language).subscribe((value) => (result = value));
  };

  it('writes the chosen language with the stored budget and answers null', () => {
    follow('fr');
    http.expectOne({ method: 'GET', url: SETTINGS_URL }).flush(settingsOf({ noteLanguage: 'de', dailyTokenBudget: 42 }));
    const put = http.expectOne({ method: 'PUT', url: SETTINGS_URL });

    expect(put.request.body).toEqual({ noteLanguage: 'fr', dailyTokenBudget: 42 });
    put.flush(null, NO_CONTENT);
    expect(result).toBeNull();
  });

  it.each(['en', 'EN-gb', 'en-GB'])('sends nothing when the stored language "%s" already is English', (stored) => {
    follow('en');
    http.expectOne({ method: 'GET', url: SETTINGS_URL }).flush(settingsOf({ noteLanguage: stored }));

    http.expectNone({ method: 'PUT', url: SETTINGS_URL });
    expect(result).toBeNull();
  });

  it('writes the language when the stored one is empty', () => {
    follow('it');
    http.expectOne({ method: 'GET', url: SETTINGS_URL }).flush(settingsOf({ noteLanguage: '' }));

    http.expectOne({ method: 'PUT', url: SETTINGS_URL }).flush(null, NO_CONTENT);
    expect(result).toBeNull();
  });

  it.each([400, 500])('answers the error key when the write is refused with %s', (status) => {
    follow('de');
    http.expectOne({ method: 'GET', url: SETTINGS_URL }).flush(settingsOf({ noteLanguage: 'en' }));
    http.expectOne({ method: 'PUT', url: SETTINGS_URL }).flush(null, { status, statusText: 'Error' });

    expect(result).toBe(ERROR_KEY);
  });

  it('answers the error key when the stored settings cannot be read, and writes nothing', () => {
    follow('de');
    http.expectOne({ method: 'GET', url: SETTINGS_URL }).error(new ProgressEvent('error'));

    http.expectNone({ method: 'PUT', url: SETTINGS_URL });
    expect(result).toBe(ERROR_KEY);
  });

  it('answers null when the session has ended (401)', () => {
    follow('de');
    http.expectOne({ method: 'GET', url: SETTINGS_URL }).flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(result).toBeNull();
  });
});
