// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The microphone facts of the browser behind one door, so the page logic can be tested without audio: whether the page is in
 * a secure context, whether getUserMedia exists, the list of microphones (names stay empty until the owner allowed the
 * microphone once; the entry "default" and entries without an id are left out, the page offers the system default itself),
 * and a probe that asks for the microphone and stops the stream at once. A failure of the probe is sorted by its name.
 * microphoneGranted says, without ever showing the permission dialog, whether the microphone is already allowed: by the
 * permission state where the browser offers it, else by the names of the microphones (they appear only once it is allowed).
 * @param deviceId - The id of the microphone to probe; null for the system default
 */
import { Injectable } from '@angular/core';
import { DEFAULT_AUDIO_DEVICE_ID } from '../../domain/constants/speech.constants';
import { microphoneFailureOf } from '../../domain/helpers/microphone-failure.helper';
import { AudioInputDevice } from '../../domain/models/speech/audio-input-device.interface';
import { MicrophoneProbe } from '../../domain/models/speech/microphone-probe.type';
import { audioConstraints, stopTracks } from './audio-constraints.helper';

const AUDIO_INPUT_KIND = 'audioinput';
const MICROPHONE_PERMISSION: PermissionName = 'microphone';
const GRANTED: PermissionState = 'granted';

@Injectable({ providedIn: 'root' })
export class MicrophoneAccessService {
  isSecureContext(): boolean {
    return globalThis.isSecureContext === true;
  }

  hasMediaDevices(): boolean {
    return typeof globalThis.navigator?.mediaDevices?.getUserMedia === 'function';
  }

  async listInputs(): Promise<readonly AudioInputDevice[]> {
    try {
      const devices = await globalThis.navigator.mediaDevices.enumerateDevices();
      return devices
        .filter((device) => device.kind === AUDIO_INPUT_KIND && device.deviceId !== '' && device.deviceId !== DEFAULT_AUDIO_DEVICE_ID)
        .map((device) => ({ deviceId: device.deviceId, label: device.label }));
    } catch {
      return [];
    }
  }

  async microphoneGranted(): Promise<boolean> {
    try {
      return (await globalThis.navigator.permissions.query({ name: MICROPHONE_PERMISSION })).state === GRANTED;
    } catch {
      return (await this.listInputs()).some((device) => device.label !== '');
    }
  }

  async probe(deviceId: string | null): Promise<MicrophoneProbe> {
    try {
      stopTracks(await globalThis.navigator.mediaDevices.getUserMedia(audioConstraints(deviceId)));
      return 'ok';
    } catch (error) {
      return microphoneFailureOf(error);
    }
  }
}
