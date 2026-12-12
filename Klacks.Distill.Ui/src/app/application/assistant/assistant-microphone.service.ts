// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The microphone of the assistant bar. toggle starts a recording (with the microphone chosen in the microphone test card of the settings, else the
 * system default), a second toggle ends it and sends it once to the speech recognition in the page language, asking for the AI correction (the server decides whether it runs); the recognised text
 * goes out through transcripts (the bar puts it into the field, the owner sends it), with the text before the local smoothing when the
 * server smoothed it, and an empty text gives a hint instead.
 * A recording ends by itself after 30 seconds, and after a pause (the speech pause of the preferences of this browser) once
 * speech was heard; it is then sent like after the second toggle and never sent to the assistant (the text only lands in the
 * field). cancel (Esc, the end of the bar, a new page language) drops it without sending anything; starting a recording ends
 * the speech first. With speech interruption on (off by default), the microphone listens while an answer is read aloud and
 * the recognition is ready, the microphone is already allowed (it never asks for the permission in the middle of a reply)
 * and no other recording holds or opens it: it keeps only the last moment in memory and sends nothing. Speech above the raised
 * threshold in every block for long enough stops the voice and turns the listening into a normal recording that keeps the
 * start of the sentence; only answers count, never the sample sentence of the settings page. The listening ends with the
 * switch and with cancel at once, and 500 ms after the voice stopped (a short stall of the answer does not close and reopen
 * the microphone); listening says that the microphone listens and is still its own, for the icon of the bar. The audio lives
 * in memory only, until it is sent. The icon is offered only while the recognition is ready (refresh asks the status route).
 * @param status - What the status route said last; null before the first answer or when it failed
 * @param available - The recognition is ready
 * @param phase - idle, starting (the permission is asked), recording or sending
 * @param level - Lit bars of the level meter
 * @param messageKey - i18n key of the last hint or failure; null when there is none
 * @param listening - The microphone listens during a spoken reply (speech interruption)
 * @param transcripts - Each recognised text, with the text before the smoothing or null
 */
import { HttpErrorResponse } from '@angular/common/http';
import { computed, DestroyRef, effect, inject, Injectable, signal, untracked } from '@angular/core';
import { Subject, Subscription } from 'rxjs';
import { AssistantMicrophoneKeys, AssistantSpeech, VoiceActivity } from '../../domain/constants/assistant-speech.constants';
import { MICROPHONE_RECORD_FAILURE_KEYS, MicrophoneRecordKeys } from '../../domain/constants/microphone-test-keys.constants';
import { SpeechErrorKeys } from '../../domain/constants/speech-error-keys.constants';
import { MILLISECONDS_PER_SECOND } from '../../domain/constants/time.constants';
import { SpeechLimits, WAV_MEDIA_TYPE } from '../../domain/constants/speech.constants';
import { StorageKeys } from '../../domain/constants/storage-keys.constants';
import { toAudioDeviceId } from '../../domain/helpers/audio-device-id.helper';
import { speechTranscribeErrorKey } from '../../domain/helpers/speech-transcribe-error-key.helper';
import { bargeInConfirmed, nextVoiceActivity, pauseEndsRecording, VOICE_ACTIVITY_START } from '../../domain/helpers/voice-activity.helper';
import { encodeWav } from '../../domain/helpers/wav-encoder.helper';
import { UiLanguage } from '../../domain/models/preferences/ui-language.type';
import { CaptureStart } from '../../domain/models/speech/capture-start.type';
import { RecognisedSpeech } from '../../domain/models/speech/recognised-speech.interface';
import { SpeechStatus } from '../../domain/models/speech/speech-status.interface';
import { TestPhase } from '../../domain/models/speech/test-phase.type';
import { VoiceActivityState } from '../../domain/models/speech/voice-activity-state.interface';
import { DataSpeechService } from '../../infrastructure/api/data-speech.service';
import { AudioCaptureService } from '../../infrastructure/media/audio-capture.service';
import { MicrophoneAccessService } from '../../infrastructure/media/microphone-access.service';
import { PreferenceStorageService } from '../../infrastructure/storage/preference-storage.service';
import { LanguageService } from '../preferences/language.service';
import { statusOf } from '../shared/http-status.helper';
import { SpeechInputPreferencesService } from '../speech/speech-input-preferences.service';
import { AssistantSpeechService } from './assistant-speech.service';

const LISTEN_WINDOW_SECONDS = (VoiceActivity.PRE_ROLL_MS + VoiceActivity.BARGE_IN_MIN_SPEECH_MS) / MILLISECONDS_PER_SECOND;
const BARGE_IN_THRESHOLD = VoiceActivity.ONSET_RMS * VoiceActivity.BARGE_IN_THRESHOLD_FACTOR;

@Injectable({ providedIn: 'root' })
export class AssistantMicrophoneService {
  private readonly api = inject(DataSpeechService);
  private readonly capture = inject(AudioCaptureService);
  private readonly access = inject(MicrophoneAccessService);
  private readonly storage = inject(PreferenceStorageService);
  private readonly language = inject(LanguageService).language;
  private readonly speech = inject(AssistantSpeechService);
  private readonly preferences = inject(SpeechInputPreferencesService);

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
  private activity: VoiceActivityState = VOICE_ACTIVITY_START;
  private monitoring = false;
  private listenOpening = false;
  private lingerTimer: ReturnType<typeof setTimeout> | null = null;
  private readonly listenSession = signal<number | null>(null);

  readonly status = this.statusValue.asReadonly();
  readonly available = computed(() => this.statusValue()?.ready === true);
  readonly phase = this.phaseValue.asReadonly();
  readonly level = this.levelValue.asReadonly();
  readonly messageKey = this.message.asReadonly();
  readonly listening = computed(() => {
    const session = this.listenSession();
    return session !== null && this.capture.session() === session;
  });
  readonly transcripts = new Subject<RecognisedSpeech>();

  constructor() {
    inject(DestroyRef).onDestroy(() => this.cancel());
    effect(() => {
      const language = this.language();
      untracked(() => {
        if (this.lastLanguage !== null && this.lastLanguage !== language) this.cancel();
        this.lastLanguage = language;
      });
    });
    effect(() => {
      const bargeIn = this.preferences.bargeIn() && this.available();
      const answering = this.speech.answering();
      untracked(() => {
        if (bargeIn && answering) {
          this.clearLinger();
          void this.listen();
        } else if (bargeIn) {
          this.lingerThenStop();
        } else {
          this.stopListening();
        }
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
    this.stopListening();
    this.run++;
    this.clearTimer();
    this.request?.unsubscribe();
    this.request = null;
    if (this.phaseValue() !== 'idle') this.capture.release();
    this.levelValue.set(0);
    this.phaseValue.set('idle');
  }

  private async begin(): Promise<void> {
    this.stopListening();
    this.speech.stop();
    this.activity = VOICE_ACTIVITY_START;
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

  private async listen(): Promise<void> {
    if (this.monitoring || this.phaseValue() !== 'idle' || this.capture.busy()) return;
    this.monitoring = true;
    this.activity = VOICE_ACTIVITY_START;
    const run = ++this.run;
    const granted = await this.access.microphoneGranted();
    if (run !== this.run) return;
    if (!granted || this.capture.busy()) {
      this.monitoring = false;
      return;
    }
    this.listenOpening = true;
    const started = await this.open(true);
    this.listenOpening = false;
    if (run !== this.run) return;
    if (started !== 'started') {
      this.monitoring = false;
      return;
    }
    this.listenSession.set(this.capture.session());
  }

  private lingerThenStop(): void {
    if (!this.monitoring || this.lingerTimer !== null) return;
    this.lingerTimer = setTimeout(() => this.stopListening(), AssistantSpeech.LISTEN_LINGER_MS);
  }

  private clearLinger(): void {
    if (this.lingerTimer !== null) clearTimeout(this.lingerTimer);
    this.lingerTimer = null;
  }

  private stopListening(): void {
    this.clearLinger();
    if (!this.monitoring) return;
    this.monitoring = false;
    this.run++;
    const session = this.listenSession();
    if (session !== null ? this.capture.session() === session : this.listenOpening) this.capture.release();
    this.listenOpening = false;
    this.listenSession.set(null);
  }

  private bargeIn(): void {
    this.clearTimer();
    this.clearLinger();
    this.monitoring = false;
    this.listenSession.set(null);
    this.capture.keepAll(AssistantSpeech.RECORDING_SECONDS + LISTEN_WINDOW_SECONDS);
    this.message.set(null);
    this.micLost = false;
    this.phaseValue.set('recording');
    this.timer = setTimeout(() => this.finish(), AssistantSpeech.RECORDING_SECONDS * MILLISECONDS_PER_SECOND);
    this.speech.stop();
  }

  private onBlock(rms: number, blockMs: number): void {
    if (this.monitoring) {
      this.activity = nextVoiceActivity(this.activity, rms, BARGE_IN_THRESHOLD, blockMs, VoiceActivity.BARGE_IN_RELEASE_FACTOR);
      if (bargeInConfirmed(this.activity)) this.bargeIn();
      return;
    }
    if (this.phaseValue() !== 'recording') return;
    this.activity = nextVoiceActivity(this.activity, rms, VoiceActivity.ONSET_RMS, blockMs);
    if (pauseEndsRecording(this.activity, this.preferences.pauseMs())) this.finish();
  }

  private async open(rolling = false): Promise<CaptureStart> {
    const stored = toAudioDeviceId(this.storage.read(StorageKeys.AUDIO_INPUT_DEVICE));
    const first = await this.start(stored, rolling);
    return stored !== null && first === 'no-device' ? this.start(null, rolling) : first;
  }

  private start(deviceId: string | null, rolling: boolean): Promise<CaptureStart> {
    return this.capture.start(
      deviceId,
      (bars) => {
        if (!this.monitoring) this.levelValue.set(bars);
      },
      () => this.onMicrophoneLost(),
      rolling ? LISTEN_WINDOW_SECONDS : AssistantSpeech.RECORDING_SECONDS,
      (rms, blockMs) => this.onBlock(rms, blockMs),
      rolling,
    );
  }

  private onMicrophoneLost(): void {
    if (this.monitoring) {
      this.stopListening();
      return;
    }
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
    this.request = this.api.transcribe(new Blob([wav], { type: WAV_MEDIA_TYPE }), this.language(), true).subscribe({
      next: (answer) => {
        this.request = null;
        this.phaseValue.set('idle');
        const text = answer.text.trim();
        if (text === '') {
          this.message.set(AssistantMicrophoneKeys.NOTHING_RECOGNISED);
        } else {
          this.transcripts.next({ text, beforeCleanup: answer.beforeCleanup?.trim() || null });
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
