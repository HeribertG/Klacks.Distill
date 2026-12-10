// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { NoteLanguageSyncService } from './note-language-sync.service';

const FOLLOW_URL = '/api/settings/note-language/ui-language';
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

  const follow = (language: 'de' | 'en' | 'fr' | 'it'): void => {
    service.follow(language).subscribe((value) => (result = value));
  };

  it('reports the UI language to the server and answers null, without reading or writing the general settings', () => {
    follow('fr');
    const put = http.expectOne({ method: 'PUT', url: FOLLOW_URL });

    expect(put.request.body).toEqual({ language: 'fr' });
    put.flush(null, NO_CONTENT);
    http.expectNone(SETTINGS_URL);
    expect(result).toBeNull();
  });

  it('reports again at every call, because the server decides whether the note language follows', () => {
    follow('de');
    http.expectOne({ method: 'PUT', url: FOLLOW_URL }).flush(null, NO_CONTENT);

    follow('de');

    http.expectOne({ method: 'PUT', url: FOLLOW_URL }).flush(null, NO_CONTENT);
    expect(result).toBeNull();
  });

  it('keeps nothing in the browser', () => {
    follow('it');
    http.expectOne({ method: 'PUT', url: FOLLOW_URL }).flush(null, NO_CONTENT);

    expect(globalThis.localStorage.length).toBe(0);
  });

  it.each([400, 500])('answers the error key when the report is refused with %s', (status) => {
    follow('de');
    http.expectOne({ method: 'PUT', url: FOLLOW_URL }).flush(null, { status, statusText: 'Error' });

    expect(result).toBe(ERROR_KEY);
  });

  it('answers the error key when the server cannot be reached', () => {
    follow('de');
    http.expectOne({ method: 'PUT', url: FOLLOW_URL }).error(new ProgressEvent('error'));

    expect(result).toBe(ERROR_KEY);
  });

  it('answers null when the session has ended (401)', () => {
    follow('de');
    http.expectOne({ method: 'PUT', url: FOLLOW_URL }).flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(result).toBeNull();
  });
});
