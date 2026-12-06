// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { MICROPHONE_CHECK_FAILURE_KEYS, MICROPHONE_RECORD_FAILURE_KEYS, MicrophoneCheckKeys, MicrophoneRecordKeys } from '../../domain/constants/microphone-test-keys.constants';
import { SpeechErrorKeys, SpeechStatusKeys } from '../../domain/constants/speech-error-keys.constants';
import { SpeechLimits } from '../../domain/constants/speech.constants';
import { StorageKeys } from '../../domain/constants/storage-keys.constants';
import { GENERIC_ERROR_KEY, UNREACHABLE_ERROR_KEY } from '../../domain/helpers/error-key.helper';
import { AudioInputDevice } from '../../domain/models/speech/audio-input-device.interface';
import { AudioRecording } from '../../domain/models/speech/audio-recording.interface';
import { CaptureStart } from '../../domain/models/speech/capture-start.type';
import { MicrophoneProbe } from '../../domain/models/speech/microphone-probe.type';
import { AudioCaptureService } from '../../infrastructure/media/audio-capture.service';
import { AudioPlaybackService } from '../../infrastructure/media/audio-playback.service';
import { MicrophoneAccessService } from '../../infrastructure/media/microphone-access.service';
import { englishTranslation } from '../../testing/translation.testing';
import { LanguageService } from '../preferences/language.service';
import { MicrophoneTestService } from './microphone-test.service';

const STATUS_URL = '/api/speech/status';
const TRANSCRIBE_URL = '/api/speech/transcribe?language=en';
const USB = 'usb-device-id';
const DEVICES: readonly AudioInputDevice[] = [
  { deviceId: USB, label: 'USB Microphone' },
  { deviceId: 'built-in', label: 'Built-in' },
];

const recordingOf = (length = 1600): AudioRecording => ({ samples: new Float32Array(length).fill(0.1), sampleRate: SpeechLimits.TARGET_SAMPLE_RATE });
const bytesOf = (blob: Blob): Promise<DataView> =>
  new Promise((resolve) => {
    const reader = new FileReader();
    reader.onload = () => resolve(new DataView(reader.result as ArrayBuffer));
    reader.readAsArrayBuffer(blob);
  });

describe('MicrophoneTestService', () => {
  let service: MicrophoneTestService;
  let http: HttpTestingController;
  let levelReport: (bars: number) => void;
  let lostReport: () => void;
  let devices: readonly AudioInputDevice[];
  const access = {
    isSecureContext: vi.fn<() => boolean>(),
    hasMediaDevices: vi.fn<() => boolean>(),
    listInputs: vi.fn<() => Promise<readonly AudioInputDevice[]>>(),
    probe: vi.fn<(deviceId: string | null) => Promise<MicrophoneProbe>>(),
  };
  const capture = {
    start: vi.fn<(deviceId: string | null, onLevel: (bars: number) => void, onLost: () => void) => Promise<CaptureStart>>(),
    stop: vi.fn<() => AudioRecording | null>(),
    release: vi.fn<() => void>(),
  };
  const playback = {
    play: vi.fn<(recording: AudioRecording, onEnded: () => void) => Promise<boolean>>(),
    stop: vi.fn<() => void>(),
    release: vi.fn<() => void>(),
  };

  const create = (): void => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        englishTranslation(),
        MicrophoneTestService,
        { provide: MicrophoneAccessService, useValue: access },
        { provide: AudioCaptureService, useValue: capture },
        { provide: AudioPlaybackService, useValue: playback },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    service = TestBed.inject(MicrophoneTestService);
  };

  const statusRequest = () => vi.waitFor(() => http.expectOne(STATUS_URL));
  const settle = async (): Promise<void> => {
    for (let round = 0; round < 5; round++) await Promise.resolve();
  };

  const line = (id: string) => service.lines().find((candidate) => candidate.id === id);

  const record = async (): Promise<void> => {
    await service.toggleRecording();
    await service.toggleRecording();
  };

  beforeEach(() => {
    globalThis.localStorage.clear();
    devices = DEVICES;
    access.isSecureContext.mockReset().mockReturnValue(true);
    access.hasMediaDevices.mockReset().mockReturnValue(true);
    access.listInputs.mockReset().mockImplementation(async () => devices);
    access.probe.mockReset().mockResolvedValue('ok');
    capture.start.mockReset().mockImplementation(async (_deviceId, onLevel, onLost) => {
      levelReport = onLevel;
      lostReport = onLost;
      return 'started';
    });
    capture.stop.mockReset().mockReturnValue(recordingOf());
    capture.release.mockReset();
    playback.play.mockReset().mockResolvedValue(true);
    playback.stop.mockReset();
    playback.release.mockReset();
  });

  afterEach(() => {
    vi.useRealTimers();
    http.verify();
    TestBed.resetTestingModule();
    globalThis.localStorage.clear();
  });

  describe('devices', () => {
    it('lists the microphones and asks for the status when the card starts', async () => {
      create();

      service.start();
      http.expectOne(STATUS_URL).flush({ engine: 'None', ready: false, reason: 'NotConfigured' });
      await settle();

      expect(service.devices()).toEqual(DEVICES);
      expect(service.labelsKnown()).toBe(true);
      expect(service.speechNotConfigured()).toBe(true);
    });

    it('says the names are unknown while every label is empty', async () => {
      devices = [{ deviceId: USB, label: '' }];
      create();

      await service.refreshDevices();

      expect(service.labelsKnown()).toBe(false);
    });

    it('keeps the choice in the browser and forgets it for the system default', async () => {
      create();
      await service.refreshDevices();

      service.selectDevice(USB);

      expect(service.selectedDeviceId()).toBe(USB);
      expect(globalThis.localStorage.getItem(StorageKeys.AUDIO_INPUT_DEVICE)).toBe(USB);

      service.selectDevice('');

      expect(service.selectedDeviceId()).toBe('');
      expect(globalThis.localStorage.getItem(StorageKeys.AUDIO_INPUT_DEVICE)).toBeNull();
    });

    it('refuses to keep text that is no device id', async () => {
      create();
      await service.refreshDevices();

      service.selectDevice('two words');

      expect(service.selectedDeviceId()).toBe('');
      expect(globalThis.localStorage.getItem(StorageKeys.AUDIO_INPUT_DEVICE)).toBeNull();
    });

    it('restores the chosen microphone, and shows the system default when it is not in the list', async () => {
      globalThis.localStorage.setItem(StorageKeys.AUDIO_INPUT_DEVICE, USB);
      create();

      expect(service.selectedDeviceId()).toBe('');
      await service.refreshDevices();

      expect(service.selectedDeviceId()).toBe(USB);
    });

    it('does not use a stored value that is no device id', () => {
      globalThis.localStorage.setItem(StorageKeys.AUDIO_INPUT_DEVICE, '<script>');
      create();

      expect(service.selectedDeviceId()).toBe('');
    });
  });

  describe('the check', () => {
    it('shows four pending lines before it runs', () => {
      create();

      expect(service.lines().map((entry) => [entry.id, entry.state, entry.textKey])).toEqual([
        ['secure-context', 'pending', MicrophoneCheckKeys.PENDING],
        ['media-devices', 'pending', MicrophoneCheckKeys.PENDING],
        ['microphone', 'pending', MicrophoneCheckKeys.PENDING],
        ['speech', 'pending', MicrophoneCheckKeys.PENDING],
      ]);
    });

    it('passes all four lines, with a real microphone request, and lists the microphones again', async () => {
      create();
      access.listInputs.mockClear();

      const run = service.runCheck();
      expect(service.diagnosing()).toBe(true);
      (await statusRequest()).flush({ engine: 'LocalStt', ready: true, reason: null });
      await run;

      expect(service.lines().map((entry) => [entry.id, entry.state])).toEqual([
        ['secure-context', 'ok'],
        ['media-devices', 'ok'],
        ['microphone', 'ok'],
        ['speech', 'ok'],
      ]);
      expect(line('speech')?.textKey).toBe(SpeechStatusKeys.READY);
      expect(access.probe).toHaveBeenCalledWith(null);
      expect(access.listInputs).toHaveBeenCalledTimes(1);
      expect(service.diagnosing()).toBe(false);
    });

    it('fails the first two lines outside a secure context, skips the microphone line and still asks for the speech recognition', async () => {
      access.isSecureContext.mockReturnValue(false);
      access.hasMediaDevices.mockReturnValue(false);
      create();

      const run = service.runCheck();
      (await statusRequest()).flush({ engine: 'LocalStt', ready: true, reason: null });
      await run;

      expect(line('secure-context')).toMatchObject({ state: 'failed', textKey: MicrophoneCheckKeys.SECURE_FAILED });
      expect(line('media-devices')).toMatchObject({ state: 'failed', textKey: MicrophoneCheckKeys.MEDIA_FAILED });
      expect(line('microphone')).toMatchObject({ state: 'skipped', textKey: MicrophoneCheckKeys.SKIPPED });
      expect(line('speech')?.state).toBe('ok');
      expect(access.probe).not.toHaveBeenCalled();
    });

    it.each([
      ['denied', MICROPHONE_CHECK_FAILURE_KEYS.denied],
      ['no-device', MICROPHONE_CHECK_FAILURE_KEYS['no-device']],
      ['failed', MICROPHONE_CHECK_FAILURE_KEYS.failed],
    ] as const)('names the text for a microphone that is %s', async (probe, key) => {
      access.probe.mockResolvedValue(probe);
      create();

      const run = service.runCheck();
      (await statusRequest()).flush({ engine: 'LocalStt', ready: true, reason: null });
      await run;

      expect(line('microphone')).toMatchObject({ state: 'failed', textKey: key });
    });

    it('falls back to the system default and forgets a chosen microphone that is gone', async () => {
      globalThis.localStorage.setItem(StorageKeys.AUDIO_INPUT_DEVICE, USB);
      access.probe.mockImplementation(async (deviceId) => (deviceId === USB ? 'no-device' : 'ok'));
      create();
      await service.refreshDevices();

      const run = service.runCheck();
      (await statusRequest()).flush({ engine: 'LocalStt', ready: true, reason: null });
      await run;

      expect(access.probe.mock.calls.map(([deviceId]) => deviceId)).toEqual([USB, null]);
      expect(line('microphone')?.state).toBe('ok');
      expect(globalThis.localStorage.getItem(StorageKeys.AUDIO_INPUT_DEVICE)).toBeNull();
    });

    it.each([
      [{ engine: 'None', ready: false, reason: 'NotConfigured' }, MicrophoneCheckKeys.SPEECH_NOT_CONFIGURED],
      [{ engine: 'LocalStt', ready: false, reason: 'Unreachable' }, SpeechStatusKeys.UNREACHABLE],
      [{ engine: 'LocalStt', ready: false, reason: 'Refused' }, SpeechStatusKeys.REFUSED],
    ])('names the text of the speech line for the status %j', async (status, key) => {
      create();

      const run = service.runCheck();
      (await statusRequest()).flush(status);
      await run;

      expect(line('speech')).toMatchObject({ state: 'failed', textKey: key });
    });

    it('names a failed status request, and skips the line when the session ended', async () => {
      create();
      let run = service.runCheck();
      (await statusRequest()).error(new ProgressEvent('error'));
      await run;
      expect(line('speech')).toMatchObject({ state: 'failed', textKey: UNREACHABLE_ERROR_KEY });

      run = service.runCheck();
      (await statusRequest()).flush(null, { status: 500, statusText: 'x' });
      await run;
      expect(line('speech')).toMatchObject({ state: 'failed', textKey: GENERIC_ERROR_KEY });

      run = service.runCheck();
      (await statusRequest()).flush(null, { status: 401, statusText: 'Unauthorized' });
      await run;
      expect(line('speech')?.state).toBe('skipped');
    });

    it('probes the system default when the stored microphone is not in the list', async () => {
      globalThis.localStorage.setItem(StorageKeys.AUDIO_INPUT_DEVICE, 'unplugged');
      create();
      await service.refreshDevices();

      const run = service.runCheck();
      (await statusRequest()).flush({ engine: 'LocalStt', ready: true, reason: null });
      await run;

      expect(access.probe.mock.calls.map(([deviceId]) => deviceId)).toEqual([null]);
      expect(globalThis.localStorage.getItem(StorageKeys.AUDIO_INPUT_DEVICE)).toBeNull();
    });

    it('does not start while a recording runs or its text is awaited', async () => {
      create();
      await service.toggleRecording();

      await service.runCheck();
      expect(service.diagnosing()).toBe(false);
      expect(access.probe).not.toHaveBeenCalled();

      await service.toggleRecording();
      expect(service.phase()).toBe('sending');
      await service.runCheck();

      expect(access.probe).not.toHaveBeenCalled();
      http.expectOne(TRANSCRIBE_URL).flush({ text: 'x' });
    });

    it('runs one check at a time', async () => {
      create();

      const first = service.runCheck();
      await service.runCheck();
      (await statusRequest()).flush({ engine: 'LocalStt', ready: true, reason: null });
      await first;

      expect(access.probe).toHaveBeenCalledTimes(1);
    });
  });

  describe('the recording', () => {
    it('opens the system default microphone, shows the level and ends after five seconds by itself', async () => {
      vi.useFakeTimers();
      create();

      await service.toggleRecording();

      expect(capture.start).toHaveBeenCalledWith(null, expect.any(Function), expect.any(Function));
      expect(service.phase()).toBe('recording');
      levelReport(7);
      expect(service.level()).toBe(7);

      await vi.advanceTimersByTimeAsync(SpeechLimits.RECORDING_MAX_MS - 1);
      expect(capture.stop).not.toHaveBeenCalled();
      await vi.advanceTimersByTimeAsync(1);

      expect(capture.stop).toHaveBeenCalledTimes(1);
      expect(service.phase()).toBe('sending');
      expect(service.level()).toBe(0);
      http.expectOne(TRANSCRIBE_URL).flush({ text: 'x' });
    });

    it('uses the chosen microphone', async () => {
      globalThis.localStorage.setItem(StorageKeys.AUDIO_INPUT_DEVICE, USB);
      create();
      await service.refreshDevices();

      await service.toggleRecording();

      expect(capture.start.mock.calls[0][0]).toBe(USB);
    });

    it('opens the system default while the list is still empty, and keeps the stored choice', async () => {
      devices = [];
      globalThis.localStorage.setItem(StorageKeys.AUDIO_INPUT_DEVICE, USB);
      create();
      await service.refreshDevices();

      await service.toggleRecording();

      expect(capture.start.mock.calls.map(([deviceId]) => deviceId)).toEqual([null]);
      expect(globalThis.localStorage.getItem(StorageKeys.AUDIO_INPUT_DEVICE)).toBe(USB);
    });

    it('opens the system default and forgets a stored microphone that is not in the list', async () => {
      globalThis.localStorage.setItem(StorageKeys.AUDIO_INPUT_DEVICE, 'unplugged');
      create();
      await service.refreshDevices();

      await service.toggleRecording();

      expect(capture.start.mock.calls.map(([deviceId]) => deviceId)).toEqual([null]);
      expect(service.selectedDeviceId()).toBe('');
      expect(service.errorKey()).toBeNull();
      expect(globalThis.localStorage.getItem(StorageKeys.AUDIO_INPUT_DEVICE)).toBeNull();
    });

    it('falls back to the system default when the chosen microphone is gone, and forgets the choice', async () => {
      globalThis.localStorage.setItem(StorageKeys.AUDIO_INPUT_DEVICE, USB);
      capture.start.mockImplementationOnce(async () => 'no-device');
      create();
      await service.refreshDevices();

      await service.toggleRecording();

      expect(capture.start.mock.calls.map(([deviceId]) => deviceId)).toEqual([USB, null]);
      expect(service.phase()).toBe('recording');
      expect(service.errorKey()).toBeNull();
      expect(globalThis.localStorage.getItem(StorageKeys.AUDIO_INPUT_DEVICE)).toBeNull();
    });

    it('sends the stop command at once as mono 16-bit WAV at 16 kHz with the language of the page, and shows the text', async () => {
      create();
      TestBed.inject(LanguageService).language.set('en');

      await service.toggleRecording();
      await service.toggleRecording();

      expect(service.phase()).toBe('sending');
      const request = http.expectOne(TRANSCRIBE_URL);
      const wav = request.request.body as Blob;
      expect(wav.type).toBe('audio/wav');
      expect(wav.size).toBe(44 + 1600 * 2);
      const header = await bytesOf(wav);
      expect(header.getUint32(24, true)).toBe(16000);
      expect(header.getUint16(22, true)).toBe(1);
      expect(header.getUint16(34, true)).toBe(16);
      request.flush({ text: '  Guten Morgen ' });

      expect(service.phase()).toBe('idle');
      expect(service.resultText()).toBe('Guten Morgen');
      expect(service.errorKey()).toBeNull();
      expect(service.hasRecording()).toBe(true);
    });

    it('sends the language of the page', async () => {
      create();
      TestBed.inject(LanguageService).language.set('it');

      await record();

      http.expectOne('/api/speech/transcribe?language=it').flush({ text: 'ciao' });
      expect(service.resultText()).toBe('ciao');
    });

    it('says nothing was recognised for an empty text', async () => {
      create();

      await record();
      http.expectOne(TRANSCRIBE_URL).flush({ text: '   ' });

      expect(service.resultText()).toBe('');
      expect(service.errorKey()).toBeNull();
    });

    it.each([
      [409, { kind: 'NotConfigured' }, SpeechErrorKeys.NOT_CONFIGURED],
      [429, { kind: 'Busy' }, SpeechErrorKeys.BUSY],
      [502, { kind: 'Unreachable' }, SpeechErrorKeys.UNREACHABLE],
      [502, { kind: 'Refused' }, SpeechErrorKeys.REFUSED],
      [502, { kind: 'BadAnswer' }, SpeechErrorKeys.BAD_ANSWER],
      [413, null, SpeechErrorKeys.TOO_LARGE],
      [415, null, SpeechErrorKeys.REJECTED],
      [400, null, SpeechErrorKeys.REJECTED],
      [500, null, GENERIC_ERROR_KEY],
    ])('names the text of a %i answer %j', async (status, body, key) => {
      create();

      await record();
      http.expectOne(TRANSCRIBE_URL).flush(body, { status, statusText: 'x' });

      expect(service.errorKey()).toBe(key);
      expect(service.resultText()).toBeNull();
      expect(service.phase()).toBe('idle');
    });

    it('says "Distill does not answer" when the API is not reachable', async () => {
      create();

      await record();
      http.expectOne(TRANSCRIBE_URL).error(new ProgressEvent('error'));

      expect(service.errorKey()).toBe(UNREACHABLE_ERROR_KEY);
      expect(service.phase()).toBe('idle');
    });

    it('says nothing for a 401 and ends the busy state', async () => {
      create();

      await record();
      http.expectOne(TRANSCRIBE_URL).flush(null, { status: 401, statusText: 'Unauthorized' });

      expect(service.errorKey()).toBeNull();
      expect(service.phase()).toBe('idle');
    });

    it('does not send a recording over the size limit of the API', async () => {
      capture.stop.mockReturnValue(recordingOf(SpeechLimits.MAX_AUDIO_BYTES / 2));
      create();

      await record();

      http.expectNone(TRANSCRIBE_URL);
      expect(service.errorKey()).toBe(SpeechErrorKeys.TOO_LARGE);
      expect(service.phase()).toBe('idle');
    });

    it.each(['denied', 'no-device', 'failed'] as const)('shows the text for a microphone that is %s and is ready again', async (failure) => {
      capture.start.mockResolvedValue(failure);
      create();

      await service.toggleRecording();

      expect(service.errorKey()).toBe(MICROPHONE_RECORD_FAILURE_KEYS[failure]);
      expect(service.phase()).toBe('idle');
      expect(service.hasRecording()).toBe(false);
    });

    it('says nothing was recorded when the stop command comes before any sound', async () => {
      capture.stop.mockReturnValue(null);
      create();

      await record();

      http.expectNone(TRANSCRIBE_URL);
      expect(service.errorKey()).toBe(MicrophoneRecordKeys.NOTHING_RECORDED);
      expect(service.phase()).toBe('idle');
    });

    it('goes back to idle without a text when the start was cancelled', async () => {
      capture.start.mockResolvedValue('cancelled');
      create();

      await service.toggleRecording();

      expect(service.phase()).toBe('idle');
      expect(service.errorKey()).toBeNull();
    });

    it('ignores the command while the permission is asked and while the text is awaited', async () => {
      let allow: (value: CaptureStart) => void = () => undefined;
      capture.start.mockImplementation(() => new Promise<CaptureStart>((resolve) => (allow = resolve)));
      create();

      const first = service.toggleRecording();
      expect(service.phase()).toBe('starting');
      await service.toggleRecording();
      expect(capture.start).toHaveBeenCalledTimes(1);
      allow('started');
      await first;
      await service.toggleRecording();
      expect(service.phase()).toBe('sending');
      await service.toggleRecording();

      expect(capture.start).toHaveBeenCalledTimes(1);
      expect(capture.stop).toHaveBeenCalledTimes(1);
      http.expectOne(TRANSCRIBE_URL).flush({ text: 'x' });
    });

    it('does not start while the check runs', async () => {
      create();

      const run = service.runCheck();
      await service.toggleRecording();

      expect(capture.start).not.toHaveBeenCalled();
      expect(service.phase()).toBe('idle');
      (await statusRequest()).flush({ engine: 'LocalStt', ready: true, reason: null });
      await run;
      await service.toggleRecording();
      expect(capture.start).toHaveBeenCalledTimes(1);
    });

    it('ends with the text for a lost microphone instead of sending silence', async () => {
      vi.useFakeTimers();
      create();
      await service.toggleRecording();
      levelReport(5);

      lostReport();

      expect(capture.release).toHaveBeenCalled();
      expect(service.phase()).toBe('idle');
      expect(service.level()).toBe(0);
      expect(service.errorKey()).toBe(MicrophoneRecordKeys.LOST);
      expect(service.hasRecording()).toBe(false);
      await vi.advanceTimersByTimeAsync(SpeechLimits.RECORDING_MAX_MS * 2);
      expect(capture.stop).not.toHaveBeenCalled();
      http.expectNone(TRANSCRIBE_URL);
    });

    it('ends with the same text when the microphone is lost while it is still being opened', async () => {
      capture.start.mockImplementation(async (_deviceId, _onLevel, onLost) => {
        onLost();
        return 'started';
      });
      create();

      await service.toggleRecording();

      expect(service.phase()).toBe('idle');
      expect(service.errorKey()).toBe(MicrophoneRecordKeys.LOST);
      expect(capture.release).toHaveBeenCalled();
    });

    it('does not mind a lost report after the recording ended', async () => {
      create();
      await record();

      lostReport();

      expect(service.phase()).toBe('sending');
      http.expectOne(TRANSCRIBE_URL).flush({ text: 'x' });
      expect(service.errorKey()).toBeNull();
    });

    it('drops the earlier recording, text and error when a new recording starts, and ends a running playback', async () => {
      create();
      await record();
      http.expectOne(TRANSCRIBE_URL).flush({ text: 'first' });
      expect(service.hasRecording()).toBe(true);

      await service.toggleRecording();

      expect(service.hasRecording()).toBe(false);
      expect(service.resultText()).toBeNull();
      expect(playback.stop).toHaveBeenCalled();
    });
  });

  describe('the playback', () => {
    const recorded = async (): Promise<void> => {
      await record();
      http.expectOne(TRANSCRIBE_URL).flush({ text: 'x' });
    };

    it('plays the recording and is not playing any more when it ends by itself', async () => {
      create();
      await recorded();

      await service.togglePlayback();

      expect(playback.play).toHaveBeenCalledTimes(1);
      expect(playback.play.mock.calls[0][0].samples.length).toBe(1600);
      expect(service.playing()).toBe(true);
      playback.play.mock.calls[0][1]();
      expect(service.playing()).toBe(false);
    });

    it('stops the playback with the second command', async () => {
      create();
      await recorded();
      await service.togglePlayback();

      await service.togglePlayback();

      expect(playback.stop).toHaveBeenCalled();
      expect(service.playing()).toBe(false);
    });

    it('says so when the playback does not start', async () => {
      playback.play.mockResolvedValue(false);
      create();
      await recorded();

      await service.togglePlayback();

      expect(service.playing()).toBe(false);
      expect(service.errorKey()).toBe(MicrophoneRecordKeys.PLAYBACK_FAILED);
    });

    it('plays nothing without a recording', async () => {
      create();

      await service.togglePlayback();

      expect(playback.play).not.toHaveBeenCalled();
    });
  });

  describe('when the card ends', () => {
    it('drops the microphone, the playback, the timer and the recording', async () => {
      vi.useFakeTimers();
      create();
      await service.toggleRecording();

      TestBed.resetTestingModule();

      expect(capture.release).toHaveBeenCalled();
      expect(playback.release).toHaveBeenCalled();
      await vi.advanceTimersByTimeAsync(SpeechLimits.RECORDING_MAX_MS * 2);
      expect(capture.stop).not.toHaveBeenCalled();
      expect((service as unknown as { recording: unknown }).recording).toBeNull();
    });

    it('keeps no recording after the stop either: it is only in the card, which is gone', async () => {
      create();
      await record();
      http.expectOne(TRANSCRIBE_URL).flush({ text: 'x' });

      TestBed.resetTestingModule();

      expect((service as unknown as { recording: unknown }).recording).toBeNull();
    });

    it('stops the microphone that arrives after the card ended while the permission was still asked', async () => {
      let allow: (value: CaptureStart) => void = () => undefined;
      capture.start.mockImplementation(() => new Promise<CaptureStart>((resolve) => (allow = resolve)));
      vi.useFakeTimers();
      create();
      const pending = service.toggleRecording();
      capture.release.mockClear();

      TestBed.resetTestingModule();
      allow('started');
      await pending;

      expect(capture.release).toHaveBeenCalled();
      await vi.advanceTimersByTimeAsync(SpeechLimits.RECORDING_MAX_MS * 2);
      expect(capture.stop).not.toHaveBeenCalled();
    });

    it('cancels the request that is open and ignores its answer', async () => {
      create();
      await record();
      const request = http.expectOne(TRANSCRIBE_URL);

      TestBed.resetTestingModule();

      expect(request.cancelled).toBe(true);
    });
  });
});
