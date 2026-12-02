// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { SpeechSettings } from '../../domain/models/speech/speech-settings.interface';
import { SpeechStatus } from '../../domain/models/speech/speech-status.interface';
import { distillRequestInterceptor } from '../http/distill-request.interceptor';
import { DataSpeechService } from './data-speech.service';

describe('DataSpeechService', () => {
  let api: DataSpeechService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(withInterceptors([distillRequestInterceptor])), provideHttpClientTesting()] });
    api = TestBed.inject(DataSpeechService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('reads the settings with a GET and no body', () => {
    let settings: SpeechSettings | null = null;
    api.settings().subscribe((value) => (settings = value));

    const request = http.expectOne('/api/speech/settings');
    request.flush({ engine: 'LocalStt', localSttUrl: 'http://127.0.0.1:8099/', hasApiKey: true });

    expect(request.request.method).toBe('GET');
    expect(request.request.body).toBeNull();
    expect(settings).toEqual({ engine: 'LocalStt', localSttUrl: 'http://127.0.0.1:8099/', hasApiKey: true });
  });

  it('saves the settings with a PUT of the JSON body and the guard header', () => {
    let done = false;
    api.updateSettings({ engine: 'LocalStt', localSttUrl: 'http://127.0.0.1:8099/', apiKey: 'secret' }).subscribe(() => (done = true));

    const request = http.expectOne('/api/speech/settings');
    request.flush(null, { status: 204, statusText: 'No Content' });

    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toEqual({ engine: 'LocalStt', localSttUrl: 'http://127.0.0.1:8099/', apiKey: 'secret' });
    expect(request.request.headers.get('X-Distill-Request')).toBe('1');
    expect(done).toBe(true);
  });

  it('reads the status with a GET', () => {
    let status: SpeechStatus | null = null;
    api.status().subscribe((value) => (status = value));

    const request = http.expectOne('/api/speech/status');
    request.flush({ engine: 'LocalStt', ready: false, reason: 'Unreachable' });

    expect(request.request.method).toBe('GET');
    expect(status).toEqual({ engine: 'LocalStt', ready: false, reason: 'Unreachable' });
  });

  it('posts the raw WAV bytes with the media type audio/wav, the language in the query and the guard header, no JSON, no multipart', () => {
    const wav = new Blob([new Uint8Array([82, 73, 70, 70])], { type: 'audio/wav' });
    let text = '';
    api.transcribe(wav, 'fr').subscribe((answer) => (text = answer.text));

    const request = http.expectOne('/api/speech/transcribe?language=fr');
    request.flush({ text: 'bonjour' });

    expect(request.request.method).toBe('POST');
    expect(request.request.body).toBe(wav);
    expect(request.request.headers.get('Content-Type')).toBe('audio/wav');
    expect(request.request.headers.get('X-Distill-Request')).toBe('1');
    expect(text).toBe('bonjour');
  });

  it('posts one piece of text as JSON with the guard header and asks for bytes, and gives the audio back', () => {
    let audio: ArrayBuffer | null = null;
    api.synthesize('Das ist ein Satz.', 'de').subscribe((value) => (audio = value));

    const request = http.expectOne('/api/speech/synthesize');
    request.flush(new Uint8Array([82, 73, 70, 70]).buffer);

    expect(request.request.method).toBe('POST');
    expect(request.request.responseType).toBe('arraybuffer');
    expect(request.request.body).toEqual({ text: 'Das ist ein Satz.', language: 'de' });
    expect(request.request.headers.get('X-Distill-Request')).toBe('1');
    expect((audio as ArrayBuffer | null)?.byteLength).toBe(4);
  });

  it('maps the answer 204 to null, nothing to speak', () => {
    let audio: ArrayBuffer | null | undefined;
    api.synthesize('| a | b |', 'en').subscribe((value) => (audio = value));

    http.expectOne('/api/speech/synthesize').flush(null, { status: 204, statusText: 'No Content' });

    expect(audio).toBeNull();
  });

  it('sends a synthesis once: a failure is not repeated and carries its body as bytes', () => {
    let error: unknown = null;
    api.synthesize('Ein Satz.', 'it').subscribe({ error: (value: unknown) => (error = value) });

    http.expectOne('/api/speech/synthesize').flush(Uint8Array.from([...'{"kind":"Busy"}'].map((character) => character.charCodeAt(0))).buffer, { status: 429, statusText: 'Too Many Requests' });

    expect((error as { status: number }).status).toBe(429);
    http.expectNone('/api/speech/synthesize');
  });

  it('reads the voice status with a GET', () => {
    let status: unknown = null;
    api.voiceStatus().subscribe((value) => (status = value));

    const request = http.expectOne('/api/speech/voice');
    request.flush({ ready: true, reason: null, spokenReplies: true, replyVoice: 'supertonic:F1' });

    expect(request.request.method).toBe('GET');
    expect(status).toEqual({ ready: true, reason: null, spokenReplies: true, replyVoice: 'supertonic:F1' });
  });

  it('sends a transcription once: a failure is not repeated', () => {
    let failed = false;
    api.transcribe(new Blob([]), 'de').subscribe({ error: () => (failed = true) });

    http.expectOne('/api/speech/transcribe?language=de').flush({ kind: 'Unreachable' }, { status: 502, statusText: 'Bad Gateway' });

    expect(failed).toBe(true);
    http.expectNone('/api/speech/transcribe?language=de');
  });
});
