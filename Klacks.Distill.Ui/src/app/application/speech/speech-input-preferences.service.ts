// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The speech input preferences of this browser (per device, never on the server): the pause that ends a recording of the
 * assistant microphone by itself, and the switch for speech interruption (speaking over a spoken reply stops it and starts a
 * recording; off by default). Both are read once from the preference store and written back at once on every change, so the
 * settings cards and the microphone of the bar always agree. switchBargeIn asks for the microphone once before it switches
 * speech interruption on (the listening never asks during a reply) and answers whether the switch is on; refused, it stays off.
 * @param pauseMs - The pause in milliseconds (500 to 3000, default 1000)
 * @param bargeIn - Speech interruption is on
 * @param on - The switch as the owner set it
 */
import { inject, Injectable, signal } from '@angular/core';
import { StorageKeys } from '../../domain/constants/storage-keys.constants';
import { MicrophoneProbe } from '../../domain/models/speech/microphone-probe.type';
import { bargeInOf, bargeInValue, clampPauseMs, pauseMsOf } from '../../domain/helpers/speech-input-preferences.helper';
import { MicrophoneAccessService } from '../../infrastructure/media/microphone-access.service';
import { PreferenceStorageService } from '../../infrastructure/storage/preference-storage.service';

const MICROPHONE_ALLOWED: MicrophoneProbe = 'ok';

@Injectable({ providedIn: 'root' })
export class SpeechInputPreferencesService {
  private readonly storage = inject(PreferenceStorageService);
  private readonly access = inject(MicrophoneAccessService);
  private readonly pause = signal(pauseMsOf(this.storage.read(StorageKeys.SPEECH_PAUSE_MS)));
  private readonly bargeInOn = signal(bargeInOf(this.storage.read(StorageKeys.BARGE_IN)));
  private switchRun = 0;

  readonly pauseMs = this.pause.asReadonly();
  readonly bargeIn = this.bargeInOn.asReadonly();

  setPauseMs(value: number): void {
    const pauseMs = clampPauseMs(value);
    this.pause.set(pauseMs);
    this.storage.write(StorageKeys.SPEECH_PAUSE_MS, `${pauseMs}`);
  }

  async switchBargeIn(on: boolean): Promise<boolean> {
    const run = ++this.switchRun;
    const allowed = !on || (await this.access.probe(null)) === MICROPHONE_ALLOWED;
    if (run !== this.switchRun) {
      return this.bargeInOn();
    }
    this.bargeInOn.set(on && allowed);
    this.storage.write(StorageKeys.BARGE_IN, bargeInValue(on && allowed));
    return on && allowed;
  }
}
