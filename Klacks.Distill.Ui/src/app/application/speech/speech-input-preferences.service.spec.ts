// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { StorageKeys } from '../../domain/constants/storage-keys.constants';
import { MicrophoneProbe } from '../../domain/models/speech/microphone-probe.type';
import { MicrophoneAccessService } from '../../infrastructure/media/microphone-access.service';
import { SpeechInputPreferencesService } from './speech-input-preferences.service';

describe('SpeechInputPreferencesService', () => {
  let probe: ReturnType<typeof vi.fn<(deviceId: string | null) => Promise<MicrophoneProbe>>>;

  beforeEach(() => {
    globalThis.localStorage.clear();
    probe = vi.fn<(deviceId: string | null) => Promise<MicrophoneProbe>>(async () => 'ok');
    TestBed.configureTestingModule({ providers: [{ provide: MicrophoneAccessService, useValue: { probe } }] });
  });

  afterEach(() => {
    globalThis.localStorage.clear();
    TestBed.resetTestingModule();
  });

  it('starts with a pause of 1000 ms and speech interruption off when nothing is stored', () => {
    const preferences = TestBed.inject(SpeechInputPreferencesService);

    expect(preferences.pauseMs()).toBe(1000);
    expect(preferences.bargeIn()).toBe(false);
  });

  it('reads what this browser stored', () => {
    globalThis.localStorage.setItem(StorageKeys.SPEECH_PAUSE_MS, '2200');
    globalThis.localStorage.setItem(StorageKeys.BARGE_IN, 'on');

    const preferences = TestBed.inject(SpeechInputPreferencesService);

    expect(preferences.pauseMs()).toBe(2200);
    expect(preferences.bargeIn()).toBe(true);
  });

  it('stores every change at once, the pause clamped, and asks for the microphone once before switching on', async () => {
    const preferences = TestBed.inject(SpeechInputPreferencesService);

    preferences.setPauseMs(4000);
    expect(await preferences.switchBargeIn(true)).toBe(true);

    expect(probe).toHaveBeenCalledTimes(1);
    expect(preferences.pauseMs()).toBe(3000);
    expect(globalThis.localStorage.getItem(StorageKeys.SPEECH_PAUSE_MS)).toBe('3000');
    expect(globalThis.localStorage.getItem(StorageKeys.BARGE_IN)).toBe('on');

    expect(await preferences.switchBargeIn(false)).toBe(false);
    expect(probe).toHaveBeenCalledTimes(1);
    expect(globalThis.localStorage.getItem(StorageKeys.BARGE_IN)).toBe('off');
  });

  it('keeps the last click when the switch goes off while the microphone question is still open', async () => {
    let answer: (probe: MicrophoneProbe) => void = () => undefined;
    probe.mockReturnValue(new Promise<MicrophoneProbe>((resolve) => (answer = resolve)));
    const preferences = TestBed.inject(SpeechInputPreferencesService);

    const switchingOn = preferences.switchBargeIn(true);
    expect(await preferences.switchBargeIn(false)).toBe(false);
    answer('ok');

    expect(await switchingOn).toBe(false);
    expect(preferences.bargeIn()).toBe(false);
    expect(globalThis.localStorage.getItem(StorageKeys.BARGE_IN)).toBe('off');
  });

  it('keeps speech interruption off when the microphone is refused', async () => {
    probe.mockResolvedValue('denied');
    const preferences = TestBed.inject(SpeechInputPreferencesService);

    expect(await preferences.switchBargeIn(true)).toBe(false);

    expect(preferences.bargeIn()).toBe(false);
    expect(globalThis.localStorage.getItem(StorageKeys.BARGE_IN)).toBe('off');
  });
});
