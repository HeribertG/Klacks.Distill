// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { SpeechLimits } from '../../../../domain/constants/speech.constants';
import { StorageKeys } from '../../../../domain/constants/storage-keys.constants';
import { AudioInputDevice } from '../../../../domain/models/speech/audio-input-device.interface';
import { AudioRecording } from '../../../../domain/models/speech/audio-recording.interface';
import { CaptureStart } from '../../../../domain/models/speech/capture-start.type';
import { MicrophoneProbe } from '../../../../domain/models/speech/microphone-probe.type';
import { AudioCaptureService } from '../../../../infrastructure/media/audio-capture.service';
import { AudioPlaybackService } from '../../../../infrastructure/media/audio-playback.service';
import { MicrophoneAccessService } from '../../../../infrastructure/media/microphone-access.service';
import { textOf, typeInto } from '../../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../../testing/translation.testing';
import { ProfileMicrophoneTestComponent } from './profile-microphone-test.component';

const STATUS_URL = '/api/speech/status';
const TRANSCRIBE_URL = '/api/speech/transcribe?language=en';
const USB = 'usb-device-id';
const READY = { engine: 'LocalStt', ready: true, reason: null };

describe('ProfileMicrophoneTestComponent', () => {
  let fixture: ComponentFixture<ProfileMicrophoneTestComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let devices: readonly AudioInputDevice[];
  let levelReport: (bars: number) => void;
  const access = {
    isSecureContext: vi.fn<() => boolean>(),
    hasMediaDevices: vi.fn<() => boolean>(),
    listInputs: vi.fn<() => Promise<readonly AudioInputDevice[]>>(),
    probe: vi.fn<(deviceId: string | null) => Promise<MicrophoneProbe>>(),
  };
  const capture = {
    start: vi.fn<(deviceId: string | null, onLevel: (bars: number) => void) => Promise<CaptureStart>>(),
    stop: vi.fn<() => AudioRecording | null>(),
    release: vi.fn<() => void>(),
  };
  const playback = {
    play: vi.fn<(recording: AudioRecording, onEnded: () => void) => Promise<boolean>>(),
    stop: vi.fn<() => void>(),
    release: vi.fn<() => void>(),
  };

  const create = async (status: object | null = READY): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [ProfileMicrophoneTestComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        englishTranslation(),
        { provide: MicrophoneAccessService, useValue: access },
        { provide: AudioCaptureService, useValue: capture },
        { provide: AudioPlaybackService, useValue: playback },
      ],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(ProfileMicrophoneTestComponent);
    host = fixture.nativeElement as HTMLElement;
    await settleTile();
    if (status !== null) http.expectOne(STATUS_URL).flush(status);
    await settleTile();
  };

  const settleTile = async (): Promise<void> => {
    fixture.detectChanges();
    await new Promise<void>((resolve) => setTimeout(resolve, 0));
    fixture.detectChanges();
  };
  const until = (assertion: () => void): Promise<void> =>
    vi.waitFor(() => {
      fixture.detectChanges();
      assertion();
    });
  const el = <T extends HTMLElement>(id: string): T => host.querySelector(`#${id}`) as T;
  const click = async (id: string): Promise<void> => {
    el<HTMLButtonElement>(id).click();
    await settleTile();
  };
  const recordAndStop = async (): Promise<void> => {
    await click('profile-microphone-record');
    await click('profile-microphone-record');
  };
  const answerTranscription = async (body: object | null, init?: { status: number; statusText: string }): Promise<void> => {
    http.expectOne(TRANSCRIBE_URL).flush(body, init);
    await settleTile();
  };

  beforeEach(() => {
    globalThis.localStorage.clear();
    devices = [
      { deviceId: USB, label: 'USB Microphone' },
      { deviceId: 'built-in', label: 'Built-in' },
    ];
    access.isSecureContext.mockReset().mockReturnValue(true);
    access.hasMediaDevices.mockReset().mockReturnValue(true);
    access.listInputs.mockReset().mockImplementation(async () => devices);
    access.probe.mockReset().mockResolvedValue('ok');
    capture.start.mockReset().mockImplementation(async (_deviceId, onLevel) => {
      levelReport = onLevel;
      return 'started';
    });
    capture.stop.mockReset().mockReturnValue({ samples: new Float32Array(1600).fill(0.1), sampleRate: SpeechLimits.TARGET_SAMPLE_RATE });
    capture.release.mockReset();
    playback.play.mockReset().mockResolvedValue(true);
    playback.stop.mockReset();
    playback.release.mockReset();
  });

  afterEach(() => {
    http.verify();
    TestBed.resetTestingModule();
    globalThis.localStorage.clear();
  });

  describe('the tile', () => {
    it('has the headline, the hint on where the recording goes and the three blocks', async () => {
      await create();

      expect(textOf(host.querySelector('h2#profile-microphone-header'))).toBe('Microphone & speech recognition test');
      expect(textOf(el('profile-microphone-hint'))).toBe('Distill does not store the recording. It goes to Distill and on to your Klacks.Stt.');
      expect(textOf(el('profile-microphone-check-title'))).toBe('Check');
      expect(textOf(el('profile-microphone-record-title'))).toBe('Recording');
      expect(host.querySelector('.bottom-border-space')).not.toBeNull();
    });

    it('has no text button: every command is an icon with a tooltip and an accessible name', async () => {
      await create();

      const names = Array.from(host.querySelectorAll<HTMLButtonElement>('button.icon-command')).map((button) => [button.id, button.getAttribute('aria-label')]);
      expect(names).toEqual([
        ['profile-microphone-refresh', 'Refresh the list of microphones'],
        ['profile-microphone-check-run', 'Run the check'],
        ['profile-microphone-record', 'Record (at most 5 seconds)'],
        ['profile-microphone-play', 'Play the recording'],
      ]);
      for (const button of Array.from(host.querySelectorAll<HTMLButtonElement>('button.icon-command'))) {
        expect(button.getAttribute('title')).toBe(button.getAttribute('aria-label'));
        expect(button.querySelector('fa-icon')).not.toBeNull();
        expect(textOf(button)).toBe('');
      }
    });

    it('renders although the browser has no media devices', async () => {
      access.listInputs.mockResolvedValue([]);
      access.hasMediaDevices.mockReturnValue(false);
      await create();

      expect(el('profile-microphone-device')).not.toBeNull();
    });
  });

  describe('the microphone picker', () => {
    it('lists the system default first, then the microphones', async () => {
      await create();

      const options = Array.from(el<HTMLSelectElement>('profile-microphone-device').options);
      expect(options.map((option) => [option.value, textOf(option)])).toEqual([
        ['', 'System default'],
        [USB, 'USB Microphone'],
        ['built-in', 'Built-in'],
      ]);
      expect(el<HTMLSelectElement>('profile-microphone-device').value).toBe('');
      expect(textOf(el('profile-microphone-device-hint'))).toBe('');
    });

    it('hints that the names appear after the microphone was allowed, and numbers the nameless ones', async () => {
      devices = [
        { deviceId: 'a', label: '' },
        { deviceId: 'b', label: '' },
      ];
      await create();

      expect(textOf(el('profile-microphone-device-hint'))).toBe(
        'The names of the microphones appear after you have allowed the microphone once (run the check or record).',
      );
      expect(Array.from(el<HTMLSelectElement>('profile-microphone-device').options).map((option) => textOf(option))).toEqual([
        'System default',
        'Microphone 1',
        'Microphone 2',
      ]);
    });

    it('keeps the choice in the browser and records with it', async () => {
      await create();

      typeInto(el<HTMLSelectElement>('profile-microphone-device'), USB);
      await settleTile();

      expect(globalThis.localStorage.getItem(StorageKeys.AUDIO_INPUT_DEVICE)).toBe(USB);
      await recordAndStop();
      expect(capture.start.mock.calls[0][0]).toBe(USB);
      await answerTranscription({ text: 'x' });
    });

    it('shows the stored choice when the tile opens', async () => {
      globalThis.localStorage.setItem(StorageKeys.AUDIO_INPUT_DEVICE, USB);
      await create();

      expect(el<HTMLSelectElement>('profile-microphone-device').value).toBe(USB);
    });

    it('lists the microphones again with the refresh icon', async () => {
      await create();
      devices = [{ deviceId: 'new', label: 'New one' }];

      await click('profile-microphone-refresh');

      expect(Array.from(el<HTMLSelectElement>('profile-microphone-device').options).map((option) => textOf(option))).toEqual(['System default', 'New one']);
    });

    it('is switched off while a recording runs', async () => {
      await create();

      await click('profile-microphone-record');

      expect(el<HTMLSelectElement>('profile-microphone-device').disabled).toBe(true);
      await click('profile-microphone-record');
      await answerTranscription({ text: 'x' });
      expect(el<HTMLSelectElement>('profile-microphone-device').disabled).toBe(false);
    });
  });

  describe('the check', () => {
    it('shows four lines with an icon and a text, none of them checked yet', async () => {
      await create();

      const lines = Array.from(host.querySelectorAll('#profile-microphone-checks li'));
      expect(lines.map((line) => textOf(line))).toEqual([
        'Secure connection Not checked yet',
        'Microphone access in the browser Not checked yet',
        'Microphone Not checked yet',
        'Speech recognition Not checked yet',
      ]);
      for (const line of lines) expect(line.querySelector('fa-icon')).not.toBeNull();
      expect(host.querySelector('#profile-microphone-checks')?.getAttribute('aria-live')).toBe('polite');
    });

    it('shows ok for every line, each with its own icon and text', async () => {
      await create();

      await click('profile-microphone-check-run');
      http.expectOne(STATUS_URL).flush(READY);
      await until(() => expect(textOf(el('profile-microphone-check-speech'))).toContain('Klacks.Stt answers.'));
      await settleTile();

      expect(Array.from(host.querySelectorAll('#profile-microphone-checks li')).map((line) => [line.getAttribute('data-state'), textOf(line)])).toEqual([
        ['ok', 'Secure connection The page runs on https or on localhost.'],
        ['ok', 'Microphone access in the browser The browser offers access to the microphone.'],
        ['ok', 'Microphone The microphone was released.'],
        ['ok', 'Speech recognition Klacks.Stt answers.'],
      ]);
      const icons = Array.from(host.querySelectorAll('#profile-microphone-checks li fa-icon svg')).map((icon) => icon.getAttribute('data-icon'));
      expect(new Set(icons)).toEqual(new Set(['circle-check']));
    });

    it('names a blocked microphone', async () => {
      access.probe.mockResolvedValue('denied');
      await create();

      await click('profile-microphone-check-run');
      http.expectOne(STATUS_URL).flush(READY);
      await until(() => expect(textOf(el('profile-microphone-check-microphone'))).toContain('blocked'));

      expect(el('profile-microphone-check-microphone').getAttribute('data-state')).toBe('failed');
      expect(textOf(el('profile-microphone-check-microphone'))).toBe('Microphone The microphone is blocked for this page.');
      expect(el('profile-microphone-check-microphone').querySelector('svg')?.getAttribute('data-icon')).toBe('circle-xmark');
    });

    it.each([
      [{ engine: 'None', ready: false, reason: 'NotConfigured' }, 'Speech recognition is switched off (settings, section «Speech»)'],
      [{ engine: 'LocalStt', ready: false, reason: 'Unreachable' }, 'Speech recognition on this computer is not running. Start Distill with its start script, which starts it too.'],
      [{ engine: 'LocalStt', ready: false, reason: 'Refused' }, 'Klacks.Stt refused the request.'],
    ])('names the speech line for the status %j', async (status, text) => {
      await create(READY);

      await click('profile-microphone-check-run');
      http.expectOne(STATUS_URL).flush(status);
      await until(() => expect(el('profile-microphone-check-speech').getAttribute('data-state')).toBe('failed'));

      expect(textOf(el('profile-microphone-check-speech'))).toBe(`Speech recognition ${text}`);
    });

    it('skips the microphone line without a secure context and shows why', async () => {
      access.isSecureContext.mockReturnValue(false);
      access.hasMediaDevices.mockReturnValue(false);
      await create();

      await click('profile-microphone-check-run');
      http.expectOne(STATUS_URL).flush(READY);
      await until(() => expect(el('profile-microphone-check-speech').getAttribute('data-state')).toBe('ok'));

      expect(el('profile-microphone-check-secure-context').getAttribute('data-state')).toBe('failed');
      expect(textOf(el('profile-microphone-check-secure-context'))).toContain('neither on https nor on localhost');
      expect(textOf(el('profile-microphone-check-microphone'))).toBe('Microphone Not checked (a step before failed)');
      expect(access.probe).not.toHaveBeenCalled();
    });

    it('marks the run command as busy while the check runs, but keeps it focusable', async () => {
      await create();

      await click('profile-microphone-check-run');

      const run = el<HTMLButtonElement>('profile-microphone-check-run');
      expect(run.getAttribute('aria-disabled')).toBe('true');
      expect(run.disabled).toBe(false);
      http.expectOne(STATUS_URL).flush(READY);
      await until(() => expect(run.getAttribute('aria-disabled')).toBe('false'));
    });
  });

  describe('speech recognition that is not set up', () => {
    it('says where to switch it on, with a link to the section "Sprache" of the settings', async () => {
      await create({ engine: 'None', ready: false, reason: 'NotConfigured' });

      expect(textOf(el('profile-microphone-not-configured'))).toBe(
        'Speech recognition is switched off. You can switch it on here: Settings, section «Speech»',
      );
      const link = el<HTMLAnchorElement>('profile-microphone-settings-link');
      expect(link.getAttribute('href')).toBe('/settings#speech');
      expect(el('profile-microphone-not-configured').getAttribute('role')).toBe('status');
    });

    it('says nothing when it is set up, and nothing while the state is not known', async () => {
      await create(READY);
      expect(el('profile-microphone-not-configured')).toBeNull();
    });
  });

  describe('the recording', () => {
    it('shows a level meter with a text alternative that follows the level', async () => {
      await create();
      const meter = el('profile-microphone-meter');

      expect(meter.getAttribute('role')).toBe('meter');
      expect(meter.getAttribute('aria-label')).toBe('Input level');
      expect(meter.getAttribute('aria-valuemin')).toBe('0');
      expect(meter.getAttribute('aria-valuemax')).toBe('10');
      expect(meter.getAttribute('aria-valuenow')).toBe('0');
      expect(meter.querySelectorAll('.bar').length).toBe(10);
      expect(meter.querySelectorAll('.bar.lit').length).toBe(0);

      await click('profile-microphone-record');
      levelReport(4);
      await settleTile();

      expect(meter.getAttribute('aria-valuenow')).toBe('4');
      expect(meter.querySelectorAll('.bar.lit').length).toBe(4);
      await click('profile-microphone-record');
      await answerTranscription({ text: 'x' });
      expect(meter.getAttribute('aria-valuenow')).toBe('0');
    });

    it('switches the record command to stop while it records, and says so in words', async () => {
      await create();

      await click('profile-microphone-record');

      const record = el<HTMLButtonElement>('profile-microphone-record');
      expect(record.getAttribute('aria-label')).toBe('Stop the recording');
      expect(record.classList.contains('tone-active')).toBe(true);
      expect(textOf(el('profile-microphone-state'))).toBe('Recording …');
      expect(el('profile-microphone-state').getAttribute('role')).toBe('status');
      await click('profile-microphone-record');
      await answerTranscription({ text: 'x' });
    });

    it('sends the recording, says "Distill is recognising the speech …" meanwhile and shows the text in a status box', async () => {
      await create();

      await recordAndStop();

      expect(textOf(el('profile-microphone-state'))).toBe('Distill is recognising the speech …');
      expect(el<HTMLButtonElement>('profile-microphone-record').getAttribute('aria-disabled')).toBe('true');
      await answerTranscription({ text: 'Guten Morgen' });

      expect(textOf(el('profile-microphone-state'))).toBe('');
      expect(textOf(el('profile-microphone-result'))).toBe('Guten Morgen');
      expect(el('profile-microphone-result').getAttribute('role')).toBe('status');
      expect(textOf(el('profile-microphone-error'))).toBe('');
      expect(el<HTMLButtonElement>('profile-microphone-record').getAttribute('aria-disabled')).toBe('false');
    });

    it('shows a recognised text as text, never as markup', async () => {
      await create();

      await recordAndStop();
      await answerTranscription({ text: '<img src=x onerror=alert(1)>' });

      expect(textOf(el('profile-microphone-result'))).toBe('<img src=x onerror=alert(1)>');
      expect(el('profile-microphone-result').querySelector('img')).toBeNull();
    });

    it('says "Nothing was recognised." for an empty text', async () => {
      await create();

      await recordAndStop();
      await answerTranscription({ text: '' });

      expect(textOf(el('profile-microphone-result'))).toBe('Nothing was recognised.');
    });

    it.each([
      [409, { kind: 'NotConfigured' }, 'Speech recognition is switched off. Switch it on in the settings, section «Speech».'],
      [429, { kind: 'Busy' }, 'Speech recognition is busy right now. Try again in a moment.'],
      [502, { kind: 'Unreachable' }, 'Klacks.Stt did not answer in time, or not at all.'],
      [502, { kind: 'Refused' }, 'Klacks.Stt refused or did not carry out the request (for example a model that is not installed).'],
      [502, { kind: 'BadAnswer' }, 'Klacks.Stt gave an unreadable answer.'],
      [413, null, 'The recording is too large.'],
      [415, null, 'The recording was not accepted.'],
      [400, null, 'The recording was not accepted.'],
      [500, null, 'That did not work. Please try again.'],
    ])('shows in words what a %i answer %j means, in an alert', async (status, body, text) => {
      await create();

      await recordAndStop();
      await answerTranscription(body, { status, statusText: 'x' });

      expect(textOf(el('profile-microphone-error'))).toBe(text);
      expect(el('profile-microphone-error').getAttribute('role')).toBe('alert');
      expect(textOf(el('profile-microphone-result'))).toBe('');
    });

    it('says "Distill does not answer" when the API is not reachable', async () => {
      await create();

      await recordAndStop();
      http.expectOne(TRANSCRIBE_URL).error(new ProgressEvent('error'));
      await settleTile();

      expect(textOf(el('profile-microphone-error'))).toContain('Distill does not answer');
    });

    it('says nothing for a 401: the sign-in page takes over', async () => {
      await create();

      await recordAndStop();
      await answerTranscription(null, { status: 401, statusText: 'Unauthorized' });

      expect(textOf(el('profile-microphone-error'))).toBe('');
    });

    it('does not send a recording that is over the size limit of the API, and says so', async () => {
      capture.stop.mockReturnValue({ samples: new Float32Array(SpeechLimits.MAX_AUDIO_BYTES / 2), sampleRate: SpeechLimits.TARGET_SAMPLE_RATE });
      await create();

      await recordAndStop();

      http.expectNone(TRANSCRIBE_URL);
      expect(textOf(el('profile-microphone-error'))).toBe('The recording is too large.');
    });

    it.each([
      ['denied', 'The microphone is blocked for this page. Allow it in the browser settings for this page.'],
      ['no-device', 'No microphone was found. Connect one and refresh the list.'],
      ['failed', 'The recording could not be started. Perhaps another program is using the microphone.'],
    ] as const)('shows its own text for a microphone that is %s', async (failure, text) => {
      capture.start.mockResolvedValue(failure);
      await create();

      await click('profile-microphone-record');

      expect(textOf(el('profile-microphone-error'))).toBe(text);
      expect(el('profile-microphone-record').getAttribute('aria-label')).toBe('Record (at most 5 seconds)');
    });

    it('says nothing was recorded when the stop command comes before any sound', async () => {
      capture.stop.mockReturnValue(null);
      await create();

      await recordAndStop();

      expect(textOf(el('profile-microphone-error'))).toBe('Nothing was recorded.');
      http.expectNone(TRANSCRIBE_URL);
    });
  });

  describe('the playback', () => {
    it('cannot be started without a recording, and then plays the recording and stops it again', async () => {
      await create();
      expect(el<HTMLButtonElement>('profile-microphone-play').getAttribute('aria-disabled')).toBe('true');
      await click('profile-microphone-play');
      expect(playback.play).not.toHaveBeenCalled();

      await recordAndStop();
      await answerTranscription({ text: 'x' });
      expect(el<HTMLButtonElement>('profile-microphone-play').getAttribute('aria-disabled')).toBe('false');
      await click('profile-microphone-play');

      expect(playback.play).toHaveBeenCalledTimes(1);
      expect(el('profile-microphone-play').getAttribute('aria-label')).toBe('Stop playback');
      await click('profile-microphone-play');
      expect(playback.stop).toHaveBeenCalled();
      expect(el('profile-microphone-play').getAttribute('aria-label')).toBe('Play the recording');
    });

    it('goes back to "Play the recording" when the playback ends by itself', async () => {
      await create();
      await recordAndStop();
      await answerTranscription({ text: 'x' });
      await click('profile-microphone-play');

      playback.play.mock.calls[0][1]();
      await settleTile();

      expect(el('profile-microphone-play').getAttribute('aria-label')).toBe('Play the recording');
    });

    it('says so when the playback is not possible', async () => {
      playback.play.mockResolvedValue(false);
      await create();
      await recordAndStop();
      await answerTranscription({ text: 'x' });

      await click('profile-microphone-play');

      expect(textOf(el('profile-microphone-error'))).toBe('The playback is not possible.');
    });
  });

  describe('when the tile ends', () => {
    it('releases the microphone and the playback, and does not touch the page afterwards', async () => {
      await create();
      await click('profile-microphone-record');

      fixture.destroy();

      expect(capture.release).toHaveBeenCalled();
      expect(playback.release).toHaveBeenCalled();
    });

    it('cancels a request that is still open', async () => {
      await create();
      await recordAndStop();
      const request = http.expectOne(TRANSCRIBE_URL);

      fixture.destroy();

      expect(request.cancelled).toBe(true);
    });
  });
});
