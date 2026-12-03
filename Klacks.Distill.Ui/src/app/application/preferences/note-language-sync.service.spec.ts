// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { StorageKeys } from '../../domain/constants/storage-keys.constants';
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
    globalThis.localStorage.clear();
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    service = TestBed.inject(NoteLanguageSyncService);
    result = undefined;
  });

  afterEach(() => {
    http.verify();
    globalThis.localStorage.clear();
  });

  const marker = (): string | null => globalThis.localStorage.getItem(StorageKeys.NOTE_LANGUAGE_ALIGNED);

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
    expect(marker()).toBe('aligned');
  });

  it('marks the browser as aligned when the stored language already is the chosen one', () => {
    follow('en');
    http.expectOne({ method: 'GET', url: SETTINGS_URL }).flush(settingsOf({ noteLanguage: 'en-GB' }));

    expect(marker()).toBe('aligned');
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
    expect(marker()).toBeNull();
  });

  it('answers the error key when the stored settings cannot be read, and writes nothing', () => {
    follow('de');
    http.expectOne({ method: 'GET', url: SETTINGS_URL }).error(new ProgressEvent('error'));

    http.expectNone({ method: 'PUT', url: SETTINGS_URL });
    expect(result).toBe(ERROR_KEY);
    expect(marker()).toBeNull();
  });

  it('answers null when the session has ended (401), and leaves no marker', () => {
    follow('de');
    http.expectOne({ method: 'GET', url: SETTINGS_URL }).flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(result).toBeNull();
    expect(marker()).toBeNull();
  });

  describe('alignOnce', () => {
    const align = (language: 'de' | 'en' | 'fr' | 'it'): void => {
      service.alignOnce(language).subscribe((value) => (result = value));
    };

    it('writes the UI language when the stored one differs, sets the marker, and does not ask again', () => {
      align('fr');
      http.expectOne({ method: 'GET', url: SETTINGS_URL }).flush(settingsOf({ noteLanguage: 'de', dailyTokenBudget: 42 }));
      http.expectOne({ method: 'PUT', url: SETTINGS_URL }).flush(null, NO_CONTENT);
      expect(result).toBeNull();
      expect(marker()).toBe('aligned');

      align('it');

      http.expectNone({ method: 'GET', url: SETTINGS_URL });
      expect(result).toBeNull();
    });

    it('does not write when the stored language already has the primary subtag of the UI language, and does not ask again', () => {
      align('en');
      http.expectOne({ method: 'GET', url: SETTINGS_URL }).flush(settingsOf({ noteLanguage: 'en-GB' }));
      http.expectNone({ method: 'PUT', url: SETTINGS_URL });
      expect(marker()).toBe('aligned');

      align('de');

      http.expectNone({ method: 'GET', url: SETTINGS_URL });
    });

    it('sends nothing when the marker is already there, so a note language set elsewhere stays', () => {
      globalThis.localStorage.setItem(StorageKeys.NOTE_LANGUAGE_ALIGNED, 'aligned');

      align('fr');

      http.expectNone({ method: 'GET', url: SETTINGS_URL });
      http.expectNone({ method: 'PUT', url: SETTINGS_URL });
      expect(result).toBeNull();
    });

    it('leaves no marker on a 401 and asks again at the next call', () => {
      align('de');
      http.expectOne({ method: 'GET', url: SETTINGS_URL }).flush(null, { status: 401, statusText: 'Unauthorized' });
      expect(result).toBeNull();
      expect(marker()).toBeNull();

      align('de');

      http.expectOne({ method: 'GET', url: SETTINGS_URL }).flush(settingsOf({ noteLanguage: 'de' }));
      expect(marker()).toBe('aligned');
    });

    it('answers the error key on a refused write and asks again at the next call', () => {
      align('de');
      http.expectOne({ method: 'GET', url: SETTINGS_URL }).flush(settingsOf({ noteLanguage: 'en' }));
      http.expectOne({ method: 'PUT', url: SETTINGS_URL }).flush(null, { status: 500, statusText: 'Error' });
      expect(result).toBe(ERROR_KEY);
      expect(marker()).toBeNull();

      align('de');

      http.expectOne({ method: 'GET', url: SETTINGS_URL }).flush(settingsOf({ noteLanguage: 'en' }));
      http.expectOne({ method: 'PUT', url: SETTINGS_URL }).flush(null, NO_CONTENT);
      expect(result).toBeNull();
    });
  });
});
