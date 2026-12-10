// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { SpeechGlossaryErrorKeys } from '../../domain/constants/speech-glossary-error-keys.constants';
import { UNREACHABLE_ERROR_KEY } from '../../domain/helpers/error-key.helper';
import { SpeechGlossaryPageService } from './speech-glossary-page.service';

const URL = '/api/speech/glossary';
const ID = '6f1c2b8e-1d2a-4c55-9a7e-0b1f2e3d4c5a';
const BODY = { term: 'Klacksy', mishearings: ['Klaxi'] };
const LIST = { builtIn: [{ term: 'Distill', mishearings: ['Distil'] }], own: [{ id: ID, ...BODY }] };
const NO_CONTENT = { status: 204, statusText: 'No Content' };
const OK = { termErrorKey: null, mishearingsErrorKey: null, errorKey: null, sessionEnded: false };

describe('SpeechGlossaryPageService', () => {
  let page: SpeechGlossaryPageService;
  let http: HttpTestingController;

  const reads = (): number => http.match((request) => request.url === URL && request.method === 'GET').length;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), SpeechGlossaryPageService] });
    page = TestBed.inject(SpeechGlossaryPageService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
    TestBed.resetTestingModule();
  });

  it('loads the list', () => {
    page.load();
    expect(page.loading()).toBe(true);

    http.expectOne(URL).flush(LIST);

    expect(page.loading()).toBe(false);
    expect(page.glossary()).toEqual(LIST);
    expect(page.errorKey()).toBeNull();
  });

  it('names a failed load', () => {
    page.load();

    http.expectOne(URL).error(new ProgressEvent('error'));

    expect(page.errorKey()).toBe(UNREACHABLE_ERROR_KEY);
    expect(page.glossary()).toBeNull();
  });

  it('adds an entry and reloads the list when it worked', async () => {
    const result = firstValueFrom(page.add(BODY));

    const post = http.expectOne((request) => request.method === 'POST');
    expect(post.request.url).toBe(URL);
    expect(post.request.body).toEqual(BODY);
    post.flush({ id: ID, ...BODY }, { status: 201, statusText: 'Created' });

    expect(await result).toEqual(OK);
    expect(reads()).toBe(1);
  });

  it('changes an entry and reloads the list when it worked', async () => {
    const result = firstValueFrom(page.update(ID, BODY));

    const put = http.expectOne(`${URL}/${ID}`);
    expect(put.request.method).toBe('PUT');
    put.flush(null, NO_CONTENT);

    expect(await result).toEqual(OK);
    expect(reads()).toBe(1);
  });

  it('deletes an entry and reloads the list when it worked', async () => {
    const result = firstValueFrom(page.remove(ID));

    const remove = http.expectOne(`${URL}/${ID}`);
    expect(remove.request.method).toBe('DELETE');
    remove.flush(null, NO_CONTENT);

    expect(await result).toEqual(OK);
    expect(reads()).toBe(1);
  });

  it('names the fields of a 400 and reloads nothing', async () => {
    const result = firstValueFrom(page.add(BODY));

    http.expectOne(URL).flush({ errors: { Term: ['x'], Mishearings: ['y'] } }, { status: 400, statusText: 'Bad Request' });

    expect(await result).toEqual({ ...OK, termErrorKey: SpeechGlossaryErrorKeys.TERM, mishearingsErrorKey: SpeechGlossaryErrorKeys.MISHEARINGS });
    expect(reads()).toBe(0);
  });

  it('names the full list for a 409 and reloads nothing', async () => {
    const result = firstValueFrom(page.add(BODY));

    http.expectOne(URL).flush(null, { status: 409, statusText: 'Conflict' });

    expect((await result).errorKey).toBe(SpeechGlossaryErrorKeys.LIMIT);
    expect(reads()).toBe(0);
  });

  it('names a vanished entry for a 404 and reloads the list', async () => {
    const result = firstValueFrom(page.remove(ID));

    http.expectOne(`${URL}/${ID}`).flush(null, { status: 404, statusText: 'Not Found' });

    expect((await result).errorKey).toBe(SpeechGlossaryErrorKeys.NOT_FOUND);
    expect(reads()).toBe(1);
  });

  it('reports a session that ended without a text', async () => {
    const result = firstValueFrom(page.update(ID, BODY));

    http.expectOne(`${URL}/${ID}`).flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(await result).toEqual({ ...OK, sessionEnded: true });
  });
});
