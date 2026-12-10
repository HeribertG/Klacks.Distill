// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { SpeechGlossary } from '../../domain/models/speech/speech-glossary.interface';
import { SpeechGlossaryEntry } from '../../domain/models/speech/speech-glossary-entry.interface';
import { distillRequestInterceptor } from '../http/distill-request.interceptor';
import { DataSpeechGlossaryService } from './data-speech-glossary.service';

const URL = '/api/speech/glossary';
const ID = '6f1c2b8e-1d2a-4c55-9a7e-0b1f2e3d4c5a';
const BODY = { term: 'Klacksy', mishearings: ['Klaxi', 'Klacksi'] };

describe('DataSpeechGlossaryService', () => {
  let api: DataSpeechGlossaryService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(withInterceptors([distillRequestInterceptor])), provideHttpClientTesting()] });
    api = TestBed.inject(DataSpeechGlossaryService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('reads the built-in and the own entries with a GET', () => {
    let glossary: SpeechGlossary | null = null;
    api.list().subscribe((value) => (glossary = value));

    const request = http.expectOne(URL);
    const answer = { builtIn: [{ term: 'Distill', mishearings: ['Distil'] }], own: [{ id: ID, ...BODY }] };
    request.flush(answer);

    expect(request.request.method).toBe('GET');
    expect(glossary).toEqual(answer);
  });

  it('adds an entry with a POST of the JSON body and the guard header, and gives the stored entry back', () => {
    let stored: SpeechGlossaryEntry | null = null;
    api.add(BODY).subscribe((value) => (stored = value));

    const request = http.expectOne(URL);
    request.flush({ id: ID, ...BODY }, { status: 201, statusText: 'Created' });

    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual(BODY);
    expect(request.request.headers.get('X-Distill-Request')).toBe('1');
    expect(stored).toEqual({ id: ID, ...BODY });
  });

  it('changes an entry with a PUT to its id and the guard header', () => {
    let done = false;
    api.update(ID, BODY).subscribe(() => (done = true));

    const request = http.expectOne(`${URL}/${ID}`);
    request.flush(null, { status: 204, statusText: 'No Content' });

    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toEqual(BODY);
    expect(request.request.headers.get('X-Distill-Request')).toBe('1');
    expect(done).toBe(true);
  });

  it('deletes an entry with a DELETE to its id and the guard header', () => {
    let done = false;
    api.remove(ID).subscribe(() => (done = true));

    const request = http.expectOne(`${URL}/${ID}`);
    request.flush(null, { status: 204, statusText: 'No Content' });

    expect(request.request.method).toBe('DELETE');
    expect(request.request.headers.get('X-Distill-Request')).toBe('1');
    expect(done).toBe(true);
  });

  it('sends a write once: a refusal is not repeated', () => {
    let failed = false;
    api.add(BODY).subscribe({ error: () => (failed = true) });

    http.expectOne(URL).flush(null, { status: 409, statusText: 'Conflict' });

    expect(failed).toBe(true);
    http.expectNone(URL);
  });
});
