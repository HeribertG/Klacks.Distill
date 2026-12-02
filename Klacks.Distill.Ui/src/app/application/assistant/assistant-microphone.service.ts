// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The microphone of the assistant bar. toggle starts a recording (with the microphone chosen in the profile test, else the
 * system default), a second toggle ends it and sends it once to the speech recognition in the page language; the recognised text
 * goes out through transcripts (the bar puts it into the field, the owner sends it) and an empty text gives a hint instead.
 * A recording ends by itself after 30 seconds; cancel (Esc, the end of the bar, a new page language) drops it without sending
 * anything; starting a recording ends the speech first. The audio lives in memory only, until it is sent. The icon is offered
 * only while the recognition is ready (refresh asks the status route).
 * @param status - What the status route said last; null before the first answer or when it failed
 * @param available - The recognition is ready
 * @param phase - idle, starting (the permission is asked), recording or sending
 * @param level - Lit bars of the level meter
 * @param messageKey - i18n key of the last hint or failure; null when there is none
 * @param transcripts - Each recognised text
 */
import { HttpErrorResponse } from '@angular/common/http';
import { computed, DestroyRef, effect, inject, Injectable, signal, untracked } from '@angular/core';
import { Subject, Subscription } from 'rxjs';
import { AssistantMicrophoneKeys, AssistantSpeech } from '../../domain/constants/assistant-speech.constants';
import { MICROPHONE_RECORD_FAILURE_KEYS, MicrophoneRecordKeys } from '../../domain/constants/microphone-test-keys.constants';
import { SpeechErrorKeys } from '../../domain/constants/speech-error-keys.constants';
import { MILLISECONDS_PER_SECOND } from '../../domain/constants/time.constants';
import { SpeechLimits, WAV_MEDIA_TYPE } from '../../domain/constants/speech.constants';
import { StorageKeys } from '../../domain/constants/storage-keys.constants';
import { toAudioDeviceId } from '../../domain/helpers/audio-device-id.helper';
import { speechTranscribeErrorKey } from '../../domain/helpers/speech-transcribe-error-key.helper';
import { encodeWav } from '../../domain/helpers/wav-encoder.helper';
import { UiLanguage } from '../../domain/models/preferences/ui-language.type';
import { CaptureStart } from '../../domain/models/speech/capture-start.type';
import { SpeechStatus } from '../../domain/models/speech/speech-status.interface';
import { TestPhase } from '../../domain/models/speech/test-phase.type';
import { DataSpeechService } from '../../infrastructure/api/data-speech.service';
import { AudioCaptureService } from '../../infrastructure/media/audio-capture.service';
import { PreferenceStorageService } from '../../infrastructure/storage/preference-storage.service';
import { LanguageService } from '../preferences/language.service';
import { statusOf } from '../shared/http-status.helper';
import { AssistantSpeechService } from './assistant-speech.service';

@Injectable({ providedIn: 'root' })
export class AssistantMicrophoneService {
  private readonly api = inject(DataSpeechService);
  private readonly capture = inject(AudioCaptureService);
  private readonly storage = inject(PreferenceStorageService);
  private readonly language = inject(LanguageService).language;
  private readonly speech = inject(AssistantSpeechService);

  private readonly statusValue = signal<SpeechStatus | null>(null);
  private readonly phaseValue = signal<TestPhase>('idle');
  private readonly levelValue = signal(0);
  private readonly message = signal<string | null>(null);
  private timer: ReturnType<typeof setTimeout> | null = null;
  private request: Subscription | null = null;
  private statusRequest: Subscription | null = null;
  private run = 0;
  private micLost = false;
  private lastLanguage: UiLanguage | null = null;

  readonly status = this.statusValue.asReadonly();
  readonly available = computed(() => this.statusValue()?.ready === true);
  readonly phase = this.phaseValue.asReadonly();
  readonly level = this.levelValue.asReadonly();
  readonly messageKey = this.message.asReadonly();
  readonly transcripts = new Subject<string>();

  constructor() {
    inject(DestroyRef).onDestroy(() => this.cancel());
    effect(() => {
      const language = this.language();
      untracked(() => {
        if (this.lastLanguage !== null && this.lastLanguage !== language) this.cancel();
        this.lastLanguage = language;
      });
    });
  }

  refresh(): void {
    this.statusRequest?.unsubscribe();
    this.statusRequest = this.api.status().subscribe({
      next: (status) => this.statusValue.set(status),
      error: () => this.statusValue.set(null),
    });
  }

  toggle(): void {
    if (this.phaseValue() === 'recording') {
      this.finish();
    } else if (this.phaseValue() === 'idle') {
      void this.begin();
    }
  }

  clearMessage(): void {
    this.message.set(null);
  }

  cancel(): void {
    this.run++;
    this.clearTimer();
    this.request?.unsubscribe();
    this.request = null;
    if (this.phaseValue() !== 'idle') this.capture.release();
    this.levelValue.set(0);
    this.phaseValue.set('idle');
  }

  private async begin(): Promise<void> {
    this.speech.stop();
    this.message.set(null);
    this.levelValue.set(0);
    this.micLost = false;
    this.phaseValue.set('starting');
    const run = ++this.run;
    const started = await this.open();
    if (run !== this.run) return;
    if (started !== 'started') {
      this.phaseValue.set('idle');
      if (started !== 'cancelled') this.message.set(MICROPHONE_RECORD_FAILURE_KEYS[started]);
      return;
    }
    if (this.micLost) {
      this.failLost();
      return;
    }
    this.phaseValue.set('recording');
    this.timer = setTimeout(() => this.finish(), AssistantSpeech.RECORDING_SECONDS * MILLISECONDS_PER_SECOND);
  }

  private async open(): Promise<CaptureStart> {
    const stored = toAudioDeviceId(this.storage.read(StorageKeys.AUDIO_INPUT_DEVICE));
    const first = await this.start(stored);
    return stored !== null && first === 'no-device' ? this.start(null) : first;
  }

  private start(deviceId: string | null): Promise<CaptureStart> {
    return this.capture.start(
      deviceId,
      (bars) => this.levelValue.set(bars),
      () => this.onMicrophoneLost(),
      AssistantSpeech.RECORDING_SECONDS,
    );
  }

  private onMicrophoneLost(): void {
    this.micLost = true;
    if (this.phaseValue() === 'recording') this.failLost();
  }

  private failLost(): void {
    this.run++;
    this.clearTimer();
    this.capture.release();
    this.levelValue.set(0);
    this.phaseValue.set('idle');
    this.message.set(MicrophoneRecordKeys.LOST);
  }

  private finish(): void {
    this.clearTimer();
    this.levelValue.set(0);
    const recording = this.capture.stop();
    if (recording === null) {
      this.phaseValue.set('idle');
      this.message.set(MicrophoneRecordKeys.NOTHING_RECORDED);
      return;
    }
    const wav = encodeWav(recording.samples, recording.sampleRate);
    if (wav.byteLength > SpeechLimits.MAX_AUDIO_BYTES) {
      this.phaseValue.set('idle');
      this.message.set(SpeechErrorKeys.TOO_LARGE);
      return;
    }
    this.phaseValue.set('sending');
    this.request = this.api.transcribe(new Blob([wav], { type: WAV_MEDIA_TYPE }), this.language()).subscribe({
      next: (answer) => {
        this.request = null;
        this.phaseValue.set('idle');
        const text = answer.text.trim();
        if (text === '') {
          this.message.set(AssistantMicrophoneKeys.NOTHING_RECOGNISED);
        } else {
          this.transcripts.next(text);
        }
      },
      error: (failure: unknown) => {
        this.request = null;
        this.phaseValue.set('idle');
        this.message.set(speechTranscribeErrorKey(statusOf(failure), failure instanceof HttpErrorResponse ? failure.error : null));
      },
    });
  }

  private clearTimer(): void {
    if (this.timer !== null) clearTimeout(this.timer);
    this.timer = null;
  }
}
