// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { FakeMediaDevices, fakeStream, installAudio, removeAudio } from '../../testing/fake-audio.testing';
import { MicrophoneAccessService } from './microphone-access.service';

const info = (kind: string, deviceId: string, label: string): MediaDeviceInfo => ({ kind, deviceId, label }) as MediaDeviceInfo;

describe('MicrophoneAccessService', () => {
  let access: MicrophoneAccessService;
  let devices: FakeMediaDevices;

  beforeEach(() => {
    devices = installAudio();
    access = TestBed.inject(MicrophoneAccessService);
  });

  afterEach(() => {
    removeAudio();
    TestBed.resetTestingModule();
  });

  describe('the browser facts', () => {
    it('says whether the page is in a secure context', () => {
      vi.stubGlobal('isSecureContext', true);
      expect(access.isSecureContext()).toBe(true);

      vi.stubGlobal('isSecureContext', false);
      expect(access.isSecureContext()).toBe(false);
    });

    it('says whether getUserMedia exists', () => {
      expect(access.hasMediaDevices()).toBe(true);

      Object.defineProperty(globalThis.navigator, 'mediaDevices', { value: undefined, configurable: true });
      expect(access.hasMediaDevices()).toBe(false);
    });
  });

  describe('listInputs', () => {
    it('lists only the microphones with an id, leaves out "default", and keeps the label', async () => {
      devices.enumerateDevices.mockResolvedValue([
        info('audioinput', 'default', 'Default - Headset'),
        info('audioinput', 'usb', 'USB Microphone'),
        info('audioinput', '', ''),
        info('audiooutput', 'speaker', 'Speaker'),
        info('videoinput', 'cam', 'Camera'),
        info('audioinput', 'plain', ''),
      ]);

      expect(await access.listInputs()).toEqual([
        { deviceId: 'usb', label: 'USB Microphone' },
        { deviceId: 'plain', label: '' },
      ]);
    });

    it('gives an empty list when the browser refuses or has no media devices', async () => {
      devices.enumerateDevices.mockRejectedValue(new Error('blocked'));
      expect(await access.listInputs()).toEqual([]);

      Object.defineProperty(globalThis.navigator, 'mediaDevices', { value: undefined, configurable: true });
      expect(await access.listInputs()).toEqual([]);
    });
  });

  describe('probe', () => {
    it('asks for the system default microphone and switches the microphone off at once', async () => {
      const { stream, stopped } = fakeStream();
      devices.getUserMedia.mockResolvedValue(stream);

      expect(await access.probe(null)).toBe('ok');

      expect(devices.getUserMedia).toHaveBeenCalledWith({
        audio: { echoCancellation: true, noiseSuppression: true, autoGainControl: false, advanced: [{ voiceIsolation: true }] },
      });
      expect(stopped()).toBe(true);
    });

    it('asks for exactly the chosen microphone', async () => {
      devices.getUserMedia.mockResolvedValue(fakeStream().stream);

      await access.probe('usb');

      expect(devices.getUserMedia).toHaveBeenCalledWith({
        audio: { echoCancellation: true, noiseSuppression: true, autoGainControl: false, advanced: [{ voiceIsolation: true }], deviceId: { exact: 'usb' } },
      });
    });

    it.each([
      ['NotAllowedError', 'denied'],
      ['SecurityError', 'denied'],
      ['NotFoundError', 'no-device'],
      ['OverconstrainedError', 'no-device'],
      ['NotReadableError', 'failed'],
    ])('sorts the failure %s as %s', async (name, expected) => {
      devices.getUserMedia.mockRejectedValue(new DOMException('x', name));

      expect(await access.probe(null)).toBe(expected);
    });

    it('says failed when getUserMedia is not there at all', async () => {
      Object.defineProperty(globalThis.navigator, 'mediaDevices', { value: undefined, configurable: true });

      expect(await access.probe(null)).toBe('failed');
    });
  });
});
