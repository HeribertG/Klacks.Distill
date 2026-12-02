// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpErrorResponse } from '@angular/common/http';
import { signal, WritableSignal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Subject } from 'rxjs';
import { StorageKeys } from '../../domain/constants/storage-keys.constants';
import { UiLanguage } from '../../domain/models/preferences/ui-language.type';
import { AudioRecording } from '../../domain/models/speech/audio-recording.interface';
import { CaptureStart } from '../../domain/models/speech/capture-start.type';
import { SpeechStatus } from '../../domain/models/speech/speech-status.interface';
import { TranscriptionResult } from '../../domain/models/speech/transcription-result.interface';
import { DataSpeechService } from '../../infrastructure/api/data-speech.service';
import { AudioCaptureService } from '../../infrastructure/media/audio-capture.service';
import { PreferenceStorageService } from '../../infrastructure/storage/preference-storage.service';
import { LanguageService } from '../preferences/language.service';
import { AssistantMicrophoneService } from './assistant-microphone.service';
import { AssistantSpeechService } from './assistant-speech.service';

const RECORDING: AudioRecording = { samples: new Float32Array(1600).fill(0.1), sampleRate: 16000 };
const READY: SpeechStatus = { engine: 'LocalStt', ready: true, reason: null };

describe('AssistantMicrophoneService', () => {
  let microphone: AssistantMicrophoneService;
  let language: WritableSignal<UiLanguage>;
  let capture: { start: ReturnType<typeof vi.fn>; stop: ReturnType<typeof vi.fn>; release: ReturnType<typeof vi.fn> };
  let api: { status: ReturnType<typeof vi.fn>; transcribe: ReturnType<typeof vi.fn> };
  let speech: { stop: ReturnType<typeof vi.fn> };
  let storage: { read: ReturnType<typeof vi.fn> };
  let statusAnswer: Subject<SpeechStatus>;
  let transcription: Subject<TranscriptionResult>;
  let onLost: () => void;
  let heard: string[];

  const record = async (): Promise<void> => {
    microphone.toggle();
    await vi.advanceTimersByTimeAsync(0);
  };

  beforeEach(() => {
    vi.useFakeTimers();
    language = signal<UiLanguage>('de');
    statusAnswer = new Subject<SpeechStatus>();
    transcription = new Subject<TranscriptionResult>();
    capture = {
      start: vi.fn(async (_device: string | null, _onLevel: (bars: number) => void, lost: () => void): Promise<CaptureStart> => {
        onLost = lost;
        return 'started';
      }),
      stop: vi.fn(() => RECORDING),
      release: vi.fn(),
    };
    api = { status: vi.fn(() => statusAnswer.asObservable()), transcribe: vi.fn(() => transcription.asObservable()) };
    speech = { stop: vi.fn() };
    storage = { read: vi.fn(() => null) };
    TestBed.configureTestingModule({
      providers: [
        { provide: AudioCaptureService, useValue: capture },
        { provide: DataSpeechService, useValue: api },
        { provide: PreferenceStorageService, useValue: storage },
        { provide: LanguageService, useValue: { language } },
        { provide: AssistantSpeechService, useValue: speech },
      ],
    });
    microphone = TestBed.inject(AssistantMicrophoneService);
    heard = [];
    microphone.transcripts.subscribe((text) => heard.push(text));
  });

  afterEach(() => {
    vi.useRealTimers();
    TestBed.resetTestingModule();
  });

  it('is available only while the recognition is ready', () => {
    expect(microphone.available()).toBe(false);

    microphone.refresh();
    statusAnswer.next({ engine: 'LocalStt', ready: false, reason: 'Unreachable' });
    expect(microphone.available()).toBe(false);

    microphone.refresh();
    statusAnswer.next(READY);
    expect(microphone.available()).toBe(true);
  });

  it('is not available when the status cannot be read', () => {
    microphone.refresh();
    statusAnswer.error(new Error('no answer'));

    expect(microphone.available()).toBe(false);
  });

  it('ends the speech, starts the system default microphone with the 30 second cap, and records', async () => {
    await record();

    expect(speech.stop).toHaveBeenCalledTimes(1);
    expect(capture.start).toHaveBeenCalledWith(null, expect.any(Function), expect.any(Function), 30);
    expect(microphone.phase()).toBe('recording');
  });

  it('uses the microphone chosen in the profile test, and falls back to the default when it is gone', async () => {
    storage.read.mockImplementation((key: string) => (key === StorageKeys.AUDIO_INPUT_DEVICE ? 'usb-1' : null));
    capture.start.mockResolvedValueOnce('no-device').mockResolvedValueOnce('started');

    await record();

    expect(capture.start.mock.calls.map((call) => call[0])).toEqual(['usb-1', null]);
    expect(microphone.phase()).toBe('recording');
  });

  it('sends exactly one transcription in the page language when the second click ends the recording, and hands out the text', async () => {
    language.set('fr');
    await record();
    microphone.toggle();

    expect(microphone.phase()).toBe('sending');
    expect(api.transcribe).toHaveBeenCalledTimes(1);
    const [blob, lang] = api.transcribe.mock.calls[0] as [Blob, string];
    expect(lang).toBe('fr');
    expect(blob.type).toBe('audio/wav');

    transcription.next({ text: '  Quelles notes sont ouvertes ? ' });

    expect(heard).toEqual(['Quelles notes sont ouvertes ?']);
    expect(microphone.phase()).toBe('idle');
    expect(microphone.messageKey()).toBeNull();
  });

  it('ignores a click while the permission is asked or the audio is sent', async () => {
    capture.start.mockImplementationOnce(() => new Promise<CaptureStart>(() => undefined));
    microphone.toggle();
    expect(microphone.phase()).toBe('starting');
    microphone.toggle();
    expect(capture.start).toHaveBeenCalledTimes(1);

    microphone.cancel();
    capture.start.mockResolvedValue('started');
    await record();
    microphone.toggle();
    microphone.toggle();
    expect(api.transcribe).toHaveBeenCalledTimes(1);
  });

  it('stops by itself after 30 seconds and sends', async () => {
    await record();

    await vi.advanceTimersByTimeAsync(29_999);
    expect(microphone.phase()).toBe('recording');
    await vi.advanceTimersByTimeAsync(1);

    expect(microphone.phase()).toBe('sending');
    expect(api.transcribe).toHaveBeenCalledTimes(1);
  });

  it('cancels without sending anything, also while sending, and ignores a late answer', async () => {
    await record();
    microphone.cancel();

    expect(microphone.phase()).toBe('idle');
    expect(capture.release).toHaveBeenCalled();
    expect(api.transcribe).not.toHaveBeenCalled();
    await vi.advanceTimersByTimeAsync(60_000);
    expect(api.transcribe).not.toHaveBeenCalled();

    await record();
    microphone.toggle();
    microphone.cancel();
    transcription.next({ text: 'late' });

    expect(heard).toEqual([]);
    expect(microphone.phase()).toBe('idle');
  });

  it('cancels when the page language changes and when the service ends', async () => {
    await record();
    language.set('en');
    TestBed.tick();

    expect(microphone.phase()).toBe('idle');
    expect(api.transcribe).not.toHaveBeenCalled();

    await record();
    TestBed.resetTestingModule();
    expect(capture.release).toHaveBeenCalled();
  });

  it('gives a hint for an empty text and hands out nothing', async () => {
    await record();
    microphone.toggle();
    transcription.next({ text: '   ' });

    expect(heard).toEqual([]);
    expect(microphone.messageKey()).toBe('assistant.microphone.nothing-recognised');
    expect(microphone.phase()).toBe('idle');
  });

  it('clears the hint at the next recording', async () => {
    await record();
    microphone.toggle();
    transcription.next({ text: '' });
    expect(microphone.messageKey()).not.toBeNull();

    await record();

    expect(microphone.messageKey()).toBeNull();
  });

  it.each([
    ['denied', 'profile.microphone.record.denied'],
    ['no-device', 'profile.microphone.record.no-device'],
    ['failed', 'profile.microphone.record.failed'],
  ] as const)('shows the text for a microphone that fails with %s', async (failure, key) => {
    capture.start.mockResolvedValue(failure);

    await record();

    expect(microphone.messageKey()).toBe(key);
    expect(microphone.phase()).toBe('idle');
  });

  it('says nothing was recorded when the capture gives nothing', async () => {
    capture.stop.mockReturnValue(null);
    await record();
    microphone.toggle();

    expect(microphone.messageKey()).toBe('profile.microphone.record.nothing');
    expect(api.transcribe).not.toHaveBeenCalled();
  });

  it('says the microphone is gone when it vanishes while recording, and sends nothing', async () => {
    await record();
    onLost();

    expect(microphone.messageKey()).toBe('profile.microphone.record.lost');
    expect(microphone.phase()).toBe('idle');
    expect(api.transcribe).not.toHaveBeenCalled();
  });

  it('refuses a recording that is too large for the route, before anything is sent', async () => {
    capture.stop.mockReturnValue({ samples: new Float32Array(5_300_000), sampleRate: 16000 });
    await record();
    microphone.toggle();

    expect(microphone.messageKey()).toBe('speech.error.too-large');
    expect(api.transcribe).not.toHaveBeenCalled();
  });

  it.each([
    [409, null, 'speech.error.not-configured'],
    [429, null, 'speech.error.busy'],
    [502, { kind: 'Unreachable' }, 'speech.error.unreachable'],
    [0, null, 'errors.unreachable'],
  ])('shows the translated text for a transcription that failed with %s', async (status, body, key) => {
    await record();
    microphone.toggle();
    transcription.error(new HttpErrorResponse({ status, error: body }));

    expect(microphone.messageKey()).toBe(key);
    expect(microphone.phase()).toBe('idle');
    expect(heard).toEqual([]);
  });

  it('shows no text for a 401, the sign-in page takes over, and sends once', async () => {
    await record();
    microphone.toggle();
    transcription.error(new HttpErrorResponse({ status: 401 }));

    expect(microphone.messageKey()).toBeNull();
    expect(api.transcribe).toHaveBeenCalledTimes(1);
  });
});
