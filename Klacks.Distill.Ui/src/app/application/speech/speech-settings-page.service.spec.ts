// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { SpeechSaveErrorKeys } from '../../domain/constants/speech-error-keys.constants';
import { GENERIC_ERROR_KEY, UNREACHABLE_ERROR_KEY } from '../../domain/helpers/error-key.helper';
import { SpeechSettingsPageService } from './speech-settings-page.service';

const SETTINGS = '/api/speech/settings';
const STATUS = '/api/speech/status';
const STORED = { engine: 'LocalStt', localSttUrl: 'http://127.0.0.1:8099/', hasApiKey: true, spokenReplies: true, replyVoice: 'supertonic:F1' };
const NO_CONTENT = { status: 204, statusText: 'No Content' };

describe('SpeechSettingsPageService', () => {
  let page: SpeechSettingsPageService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), SpeechSettingsPageService] });
    page = TestBed.inject(SpeechSettingsPageService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
    TestBed.resetTestingModule();
  });

  it('loads the settings and the status on their own', () => {
    page.load();
    expect(page.settingsLoading()).toBe(true);
    expect(page.statusLoading()).toBe(true);

    http.expectOne(SETTINGS).flush(STORED);
    expect(page.settings()).toEqual(STORED);
    expect(page.statusLoading()).toBe(true);

    http.expectOne(STATUS).flush({ engine: 'LocalStt', ready: true, reason: null });
    expect(page.status()?.ready).toBe(true);
    expect(page.settingsErrorKey()).toBeNull();
    expect(page.statusErrorKey()).toBeNull();
  });

  it('keeps the other answer when one load fails, and names the failure', () => {
    page.load();

    http.expectOne(SETTINGS).error(new ProgressEvent('error'));
    http.expectOne(STATUS).flush({ engine: 'None', ready: false, reason: 'NotConfigured' });

    expect(page.settingsErrorKey()).toBe(UNREACHABLE_ERROR_KEY);
    expect(page.settings()).toBeNull();
    expect(page.status()?.reason).toBe('NotConfigured');
    expect(page.statusErrorKey()).toBeNull();
  });

  it('loads only the status again on request', () => {
    page.loadStatus();

    http.expectOne(STATUS).flush({ engine: 'LocalStt', ready: false, reason: 'Refused' });
    http.expectNone(SETTINGS);
    expect(page.status()?.reason).toBe('Refused');
  });

  it('gives no text for a 401: the session interceptor opens the sign-in page', () => {
    page.load();

    http.expectOne(SETTINGS).flush(null, { status: 401, statusText: 'Unauthorized' });
    http.expectOne(STATUS).flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(page.settingsErrorKey()).toBeNull();
    expect(page.statusErrorKey()).toBeNull();
  });

  describe('save', () => {
    it('sends the request, reloads the settings and the status when it worked, and says so', async () => {
      const result = firstValueFrom(page.save({ engine: 'LocalStt', apiKey: 'secret' }));

      const put = http.expectOne(SETTINGS);
      expect(put.request.method).toBe('PUT');
      expect(put.request.body).toEqual({ engine: 'LocalStt', apiKey: 'secret' });
      put.flush(null, NO_CONTENT);

      expect(await result).toEqual({ errorKey: null, sessionEnded: false });
      expect(http.match(SETTINGS).map((request) => request.request.method)).toEqual(['GET']);
      http.expectOne(STATUS);
    });

    it('does not reload anything after a refusal and names the field of a 400', async () => {
      const result = firstValueFrom(page.save({ engine: 'LocalStt', localSttUrl: 'ftp://x/' }));

      http.expectOne(SETTINGS).flush({ errors: { LocalSttUrl: ['The input was not valid.'] } }, { status: 400, statusText: 'Bad Request' });

      expect(await result).toEqual({ errorKey: SpeechSaveErrorKeys.ADDRESS, sessionEnded: false });
      http.expectNone(STATUS);
    });

    it.each([
      [413, SpeechSaveErrorKeys.TOO_LARGE],
      [500, GENERIC_ERROR_KEY],
    ])('names the text of status %i', async (status, key) => {
      const result = firstValueFrom(page.save({ engine: 'None' }));

      http.expectOne(SETTINGS).flush(null, { status, statusText: 'x' });

      expect((await result).errorKey).toBe(key);
    });

    it('says "Distill does not answer" when the API is not reachable', async () => {
      const result = firstValueFrom(page.save({ engine: 'None' }));

      http.expectOne(SETTINGS).error(new ProgressEvent('error'));

      expect((await result).errorKey).toBe(UNREACHABLE_ERROR_KEY);
    });

    it('reports a session that ended without a text', async () => {
      const result = firstValueFrom(page.save({ engine: 'None' }));

      http.expectOne(SETTINGS).flush(null, { status: 401, statusText: 'Unauthorized' });

      expect(await result).toEqual({ errorKey: null, sessionEnded: true });
    });

    it('never keeps the typed key: nothing of the page state holds it', async () => {
      const result = firstValueFrom(page.save({ engine: 'LocalStt', apiKey: 'sk-secret-value-12345' }));
      http.expectOne(SETTINGS).flush(null, { status: 500, statusText: 'x' });
      await result;

      expect(JSON.stringify([page.settings(), page.status()])).not.toContain('sk-secret-value-12345');
    });
  });
});
