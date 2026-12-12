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
import { MicrophoneAccessService } from '../../infrastructure/media/microphone-access.service';
import { PreferenceStorageService } from '../../infrastructure/storage/preference-storage.service';
import { LanguageService } from '../preferences/language.service';
import { SpeechInputPreferencesService } from '../speech/speech-input-preferences.service';
import { AssistantMicrophoneService } from './assistant-microphone.service';
import { AssistantSpeechService } from './assistant-speech.service';

const RECORDING: AudioRecording = { samples: new Float32Array(1600).fill(0.1), sampleRate: 16000 };
const READY: SpeechStatus = { engine: 'LocalStt', ready: true, reason: null };
const BLOCK_MS = 128;
const LOUD = 0.05;
const ECHO = 0.02;
const QUIET = 0.001;

describe('AssistantMicrophoneService', () => {
  let microphone: AssistantMicrophoneService;
  let language: WritableSignal<UiLanguage>;
  let capture: {
    start: ReturnType<typeof vi.fn>;
    stop: ReturnType<typeof vi.fn>;
    release: ReturnType<typeof vi.fn>;
    keepAll: ReturnType<typeof vi.fn>;
    session: WritableSignal<number | null>;
    busy: ReturnType<typeof vi.fn>;
  };
  let access: { microphoneGranted: ReturnType<typeof vi.fn> };
  let starting: boolean;
  let api: { status: ReturnType<typeof vi.fn>; transcribe: ReturnType<typeof vi.fn> };
  let speech: { stop: ReturnType<typeof vi.fn>; answering: WritableSignal<boolean> };
  let preferences: { pauseMs: WritableSignal<number>; bargeIn: WritableSignal<boolean> };
  let onBlock: (rms: number, blockMs: number) => void;
  let storage: { read: ReturnType<typeof vi.fn> };
  let statusAnswer: Subject<SpeechStatus>;
  let transcription: Subject<TranscriptionResult>;
  let onLost: () => void;
  let heard: string[];
  let originals: (string | null)[];

  const record = async (): Promise<void> => {
    microphone.toggle();
    await vi.advanceTimersByTimeAsync(0);
  };
  const blocks = (rms: number, count: number): void => {
    for (let index = 0; index < count; index++) onBlock(rms, BLOCK_MS);
  };
  const ready = (): void => {
    microphone.refresh();
    statusAnswer.next(READY);
  };
  const startReply = async (): Promise<void> => {
    speech.answering.set(true);
    TestBed.tick();
    await vi.advanceTimersByTimeAsync(0);
  };

  beforeEach(() => {
    vi.useFakeTimers();
    language = signal<UiLanguage>('de');
    statusAnswer = new Subject<SpeechStatus>();
    transcription = new Subject<TranscriptionResult>();
    capture = {
      start: vi.fn(
        async (
          _device: string | null,
          _onLevel: (bars: number) => void,
          lost: () => void,
          _seconds: number,
          block: (rms: number, blockMs: number) => void,
        ): Promise<CaptureStart> => {
          onLost = lost;
          onBlock = block;
          capture.session.set((capture.session() ?? 0) + 1);
          return 'started';
        },
      ),
      stop: vi.fn(() => {
        capture.session.set(null);
        return RECORDING;
      }),
      release: vi.fn(() => {
        capture.session.set(null);
      }),
      keepAll: vi.fn(),
      session: signal<number | null>(null),
      busy: vi.fn(() => starting || capture.session() !== null),
    };
    starting = false;
    access = { microphoneGranted: vi.fn(async () => true) };
    api = { status: vi.fn(() => statusAnswer.asObservable()), transcribe: vi.fn(() => transcription.asObservable()) };
    speech = {
      stop: vi.fn(() => speech.answering.set(false)),
      answering: signal(false),
    };
    preferences = { pauseMs: signal(1000), bargeIn: signal(false) };
    storage = { read: vi.fn(() => null) };
    TestBed.configureTestingModule({
      providers: [
        { provide: AudioCaptureService, useValue: capture },
        { provide: DataSpeechService, useValue: api },
        { provide: PreferenceStorageService, useValue: storage },
        { provide: LanguageService, useValue: { language } },
        { provide: AssistantSpeechService, useValue: speech },
        { provide: SpeechInputPreferencesService, useValue: preferences },
        { provide: MicrophoneAccessService, useValue: access },
      ],
    });
    microphone = TestBed.inject(AssistantMicrophoneService);
    heard = [];
    originals = [];
    microphone.transcripts.subscribe((spoken) => {
      heard.push(spoken.text);
      originals.push(spoken.beforeCleanup);
    });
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
    expect(capture.start).toHaveBeenCalledWith(null, expect.any(Function), expect.any(Function), 30, expect.any(Function), false);
    expect(microphone.phase()).toBe('recording');
  });

  it('uses the microphone chosen in the profile test, and falls back to the default when it is gone', async () => {
    storage.read.mockImplementation((key: string) => (key === StorageKeys.AUDIO_INPUT_DEVICE ? 'usb-1' : null));
    capture.start.mockResolvedValueOnce('no-device').mockResolvedValueOnce('started');

    await record();

    expect(capture.start.mock.calls.map((call) => call[0])).toEqual(['usb-1', null]);
    expect(microphone.phase()).toBe('recording');
  });

  it('sends exactly one transcription in the page language with the AI correction asked for when the second click ends the recording, and hands out the text', async () => {
    language.set('fr');
    await record();
    microphone.toggle();

    expect(microphone.phase()).toBe('sending');
    expect(api.transcribe).toHaveBeenCalledTimes(1);
    const [blob, lang, correct] = api.transcribe.mock.calls[0] as [Blob, string, boolean];
    expect(lang).toBe('fr');
    expect(correct).toBe(true);
    expect(blob.type).toBe('audio/wav');

    transcription.next({ text: '  Quelles notes sont ouvertes ? ' });

    expect(heard).toEqual(['Quelles notes sont ouvertes ?']);
    expect(originals).toEqual([null]);
    expect(microphone.phase()).toBe('idle');
    expect(microphone.messageKey()).toBeNull();
  });

  it('hands out the text before the smoothing with the smoothed text, trimmed, and none when it is blank', async () => {
    await record();
    microphone.toggle();
    transcription.next({ text: 'Zeig mir die Notizen.', beforeCleanup: ' Ähm, zeig mir die Notizen. ' });
    transcription = new Subject<TranscriptionResult>();

    await record();
    microphone.toggle();
    transcription.next({ text: 'Zeig mir die Notizen.', beforeCleanup: '  ' });

    expect(heard).toEqual(['Zeig mir die Notizen.', 'Zeig mir die Notizen.']);
    expect(originals).toEqual(['Ähm, zeig mir die Notizen.', null]);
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
    ['denied', 'settings.speech.microphone.record.denied'],
    ['no-device', 'settings.speech.microphone.record.no-device'],
    ['failed', 'settings.speech.microphone.record.failed'],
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

    expect(microphone.messageKey()).toBe('settings.speech.microphone.record.nothing');
    expect(api.transcribe).not.toHaveBeenCalled();
  });

  it('says the microphone is gone when it vanishes while recording, and sends nothing', async () => {
    await record();
    onLost();

    expect(microphone.messageKey()).toBe('settings.speech.microphone.record.lost');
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

  describe('speech pause', () => {
    it('ends the recording after 1000 ms of silence once speech was heard, and only puts the text into the field', async () => {
      await record();
      blocks(LOUD, 3);
      blocks(QUIET, 7);
      expect(microphone.phase()).toBe('recording');

      blocks(QUIET, 1);

      expect(microphone.phase()).toBe('sending');
      expect(api.transcribe).toHaveBeenCalledTimes(1);
      transcription.next({ text: 'Welche Notizen sind offen' });
      expect(heard).toEqual(['Welche Notizen sind offen']);
      expect(microphone.phase()).toBe('idle');
    });

    it('never ends a recording in which nobody spoke yet', async () => {
      await record();

      blocks(QUIET, 40);

      expect(microphone.phase()).toBe('recording');
      expect(api.transcribe).not.toHaveBeenCalled();
    });

    it('uses the pause of this browser', async () => {
      preferences.pauseMs.set(2000);
      await record();
      blocks(LOUD, 1);
      blocks(QUIET, 15);
      expect(microphone.phase()).toBe('recording');

      blocks(QUIET, 1);

      expect(microphone.phase()).toBe('sending');
    });
  });

  describe('speech interruption', () => {
    it('does not open the microphone while it is off, the default', async () => {
      ready();
      await startReply();

      expect(capture.start).not.toHaveBeenCalled();
    });

    it('does not listen while the recognition is not ready', async () => {
      preferences.bargeIn.set(true);
      await startReply();

      expect(capture.start).not.toHaveBeenCalled();
    });

    it('never asks for the microphone during a reply: without a permission given before, it does not listen', async () => {
      access.microphoneGranted.mockResolvedValue(false);
      preferences.bargeIn.set(true);
      ready();

      await startReply();

      expect(access.microphoneGranted).toHaveBeenCalledTimes(1);
      expect(capture.start).not.toHaveBeenCalled();
      expect(microphone.listening()).toBe(false);
    });

    it('does not disturb a recording that still waits for its permission (the profile test)', async () => {
      preferences.bargeIn.set(true);
      ready();
      starting = true;

      await startReply();

      expect(capture.start).not.toHaveBeenCalled();
      expect(capture.release).not.toHaveBeenCalled();
    });

    it('ignores an echo that peaks once and then stays under the raised threshold', async () => {
      preferences.bargeIn.set(true);
      ready();
      await startReply();

      onBlock(0.03, BLOCK_MS);
      blocks(ECHO, 20);

      expect(speech.stop).not.toHaveBeenCalled();
      expect(microphone.listening()).toBe(true);
    });

    it('does not take a microphone that another recording holds', async () => {
      preferences.bargeIn.set(true);
      ready();
      capture.session.set(7);

      await startReply();

      expect(capture.start).not.toHaveBeenCalled();
    });

    it('listens during a spoken reply with a short rolling window, shows no level and sends nothing', async () => {
      preferences.bargeIn.set(true);
      ready();
      await startReply();

      expect(capture.start).toHaveBeenCalledWith(null, expect.any(Function), expect.any(Function), 0.8, expect.any(Function), true);
      expect(microphone.phase()).toBe('idle');
      expect(microphone.listening()).toBe(true);
      const onLevel = capture.start.mock.calls[0][1] as (bars: number) => void;
      onLevel(7);
      expect(microphone.level()).toBe(0);
      blocks(ECHO, 20);
      expect(speech.stop).not.toHaveBeenCalled();
      expect(api.transcribe).not.toHaveBeenCalled();
    });

    it('stops the voice after 400 ms of speech above the raised threshold and turns the listening into a normal recording', async () => {
      preferences.bargeIn.set(true);
      ready();
      await startReply();

      blocks(LOUD, 3);
      expect(speech.stop).not.toHaveBeenCalled();
      blocks(LOUD, 1);

      expect(speech.stop).toHaveBeenCalledTimes(1);
      expect(capture.keepAll).toHaveBeenCalledWith(30.8);
      expect(microphone.listening()).toBe(false);
      expect(capture.release).not.toHaveBeenCalled();
      expect(microphone.phase()).toBe('recording');
      TestBed.tick();
      expect(capture.release).not.toHaveBeenCalled();
      expect(api.transcribe).not.toHaveBeenCalled();

      blocks(QUIET, 8);

      expect(microphone.phase()).toBe('sending');
      expect(api.transcribe).toHaveBeenCalledTimes(1);
    });

    it('keeps listening through a short stall of the reply and closes 500 ms after it ended', async () => {
      preferences.bargeIn.set(true);
      ready();
      await startReply();

      speech.answering.set(false);
      TestBed.tick();
      await vi.advanceTimersByTimeAsync(400);
      await startReply();
      await vi.advanceTimersByTimeAsync(1000);
      expect(capture.release).not.toHaveBeenCalled();
      expect(capture.start).toHaveBeenCalledTimes(1);
      expect(microphone.listening()).toBe(true);

      speech.answering.set(false);
      TestBed.tick();
      await vi.advanceTimersByTimeAsync(499);
      expect(capture.release).not.toHaveBeenCalled();
      await vi.advanceTimersByTimeAsync(1);
      expect(capture.release).toHaveBeenCalledTimes(1);
      expect(microphone.listening()).toBe(false);
    });

    it('closes the microphone when the reply ends, when the switch goes off, and on cancel', async () => {
      preferences.bargeIn.set(true);
      ready();
      await startReply();
      speech.answering.set(false);
      TestBed.tick();
      await vi.advanceTimersByTimeAsync(500);
      expect(capture.release).toHaveBeenCalledTimes(1);

      await startReply();
      preferences.bargeIn.set(false);
      TestBed.tick();
      expect(capture.release).toHaveBeenCalledTimes(2);

      preferences.bargeIn.set(true);
      TestBed.tick();
      await vi.advanceTimersByTimeAsync(0);
      microphone.cancel();
      expect(capture.release).toHaveBeenCalledTimes(3);
      expect(microphone.phase()).toBe('idle');
      expect(api.transcribe).not.toHaveBeenCalled();
    });

    it('gives exactly one normal recording when the owner clicks while the listening microphone is still being opened', async () => {
      let answerListen: (result: CaptureStart) => void = () => undefined;
      capture.start.mockImplementationOnce(() => new Promise<CaptureStart>((resolve) => (answerListen = resolve)));
      preferences.bargeIn.set(true);
      ready();
      await startReply();

      await record();
      answerListen('cancelled');
      await vi.advanceTimersByTimeAsync(0);

      expect(capture.start).toHaveBeenCalledTimes(2);
      expect(capture.start).toHaveBeenLastCalledWith(null, expect.any(Function), expect.any(Function), 30, expect.any(Function), false);
      expect(capture.release).toHaveBeenCalledTimes(1);
      expect(microphone.phase()).toBe('recording');
    });

    it('leaves the microphone alone when another recording took it over before the reply ends', async () => {
      preferences.bargeIn.set(true);
      ready();
      await startReply();
      capture.session.set(99);
      expect(microphone.listening()).toBe(false);

      speech.answering.set(false);
      TestBed.tick();
      await vi.advanceTimersByTimeAsync(500);

      expect(capture.release).not.toHaveBeenCalled();
    });

    it('lets a click during the listening start a normal recording', async () => {
      preferences.bargeIn.set(true);
      ready();
      await startReply();

      await record();

      expect(capture.start).toHaveBeenLastCalledWith(null, expect.any(Function), expect.any(Function), 30, expect.any(Function), false);
      expect(speech.stop).toHaveBeenCalled();
      expect(microphone.phase()).toBe('recording');
    });
  });
});
