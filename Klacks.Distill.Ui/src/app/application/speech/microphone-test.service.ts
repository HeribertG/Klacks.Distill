// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Logic of the card "Mikrofon & Spracherkennung Test" of the section "Sprache" of the settings page, provided by the card, so everything ends with it.
 * The microphone list (names appear after the microphone was allowed once) and the chosen microphone, which is kept in the
 * browser as a preference; it is used only while it is in the list (the list is empty before the first permission, so the
 * system default is used then), and a chosen microphone that is not in the list or is gone falls back to the system default
 * and is forgotten, so the picker always shows the microphone that is really used. The check of four lines (secure context,
 * getUserMedia, a real microphone request, the speech recognition from the status route), each with a state and a text; it
 * does not start while a recording runs, and a recording does not start while the check runs. The recording: at most five
 * seconds (the stop command ends it earlier; a microphone that vanishes meanwhile ends it with a text instead of sending
 * silence), a level meter, playback, and the transcription: the recording is encoded as mono 16-bit WAV at 16 kHz, checked
 * against the size limit of the API before anything is sent, sent once in the language of the page, and the text (or "nothing
 * recognised", or the text of the failure) is shown. The recording lives in memory only: it is replaced by the next one and
 * dropped, together with the microphone, the timer and the playback, when the card ends (also while the permission is still
 * being asked).
 * @param devices - The microphones the browser lists
 * @param selectedDeviceId - The id of the chosen microphone as the list shows it; empty for the system default
 * @param labelsKnown - True once the browser gives names for the microphones
 * @param lines - The four lines of the check
 * @param diagnosing - True while the check runs
 * @param status - The state of the speech recognition from the last status answer; null before the first answer
 * @param speechNotConfigured - True when the speech recognition is not set up
 * @param phase - idle, starting (the permission is asked), recording or sending
 * @param level - Lit bars of the level meter
 * @param hasRecording - A recording can be played
 * @param playing - The recording is playing
 * @param resultText - The recognised text; an empty text means that nothing was recognised; null when there is no result
 * @param errorKey - i18n key of the text of the last failure; null when there is none
 */
import { HttpErrorResponse } from '@angular/common/http';
import { computed, DestroyRef, inject, Injectable, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { firstValueFrom } from 'rxjs';
import {
  MICROPHONE_CHECK_FAILURE_KEYS,
  MICROPHONE_RECORD_FAILURE_KEYS,
  MicrophoneCheckKeys,
  MicrophoneRecordKeys,
} from '../../domain/constants/microphone-test-keys.constants';
import { HttpStatus } from '../../domain/constants/http-status.constants';
import { SpeechErrorKeys } from '../../domain/constants/speech-error-keys.constants';
import { SpeechReason, SpeechLimits, WAV_MEDIA_TYPE } from '../../domain/constants/speech.constants';
import { StorageKeys } from '../../domain/constants/storage-keys.constants';
import { errorKeyFor } from '../../domain/helpers/error-key.helper';
import { toAudioDeviceId } from '../../domain/helpers/audio-device-id.helper';
import { speechStatusTextKey } from '../../domain/helpers/speech-status-text.helper';
import { speechTranscribeErrorKey } from '../../domain/helpers/speech-transcribe-error-key.helper';
import { encodeWav } from '../../domain/helpers/wav-encoder.helper';
import { AudioInputDevice } from '../../domain/models/speech/audio-input-device.interface';
import { AudioRecording } from '../../domain/models/speech/audio-recording.interface';
import { DiagnosticId } from '../../domain/models/speech/diagnostic-id.type';
import { DiagnosticLine } from '../../domain/models/speech/diagnostic-line.interface';
import { DiagnosticState } from '../../domain/models/speech/diagnostic-state.type';
import { SpeechStatus } from '../../domain/models/speech/speech-status.interface';
import { StatusAnswer } from '../../domain/models/speech/status-answer.type';
import { TestPhase } from '../../domain/models/speech/test-phase.type';
import { DataSpeechService } from '../../infrastructure/api/data-speech.service';
import { AudioCaptureService } from '../../infrastructure/media/audio-capture.service';
import { AudioPlaybackService } from '../../infrastructure/media/audio-playback.service';
import { MicrophoneAccessService } from '../../infrastructure/media/microphone-access.service';
import { PreferenceStorageService } from '../../infrastructure/storage/preference-storage.service';
import { LanguageService } from '../preferences/language.service';
import { statusOf } from '../shared/http-status.helper';

const CHECK_IDS: readonly DiagnosticId[] = ['secure-context', 'media-devices', 'microphone', 'speech'];
const INITIAL_LINES: readonly DiagnosticLine[] = CHECK_IDS.map((id) => ({ id, state: 'pending', textKey: MicrophoneCheckKeys.PENDING }));
const STATE_TEXT_KEYS: Readonly<Partial<Record<DiagnosticState, string>>> = {
  pending: MicrophoneCheckKeys.PENDING,
  running: MicrophoneCheckKeys.RUNNING,
  skipped: MicrophoneCheckKeys.SKIPPED,
};

@Injectable()
export class MicrophoneTestService {
  private readonly access = inject(MicrophoneAccessService);
  private readonly capture = inject(AudioCaptureService);
  private readonly playback = inject(AudioPlaybackService);
  private readonly api = inject(DataSpeechService);
  private readonly storage = inject(PreferenceStorageService);
  private readonly language = inject(LanguageService).language;
  private readonly destroyRef = inject(DestroyRef);

  private readonly deviceList = signal<readonly AudioInputDevice[]>([]);
  private readonly storedDeviceId = signal(toAudioDeviceId(this.storage.read(StorageKeys.AUDIO_INPUT_DEVICE)) ?? '');
  private readonly lineList = signal<readonly DiagnosticLine[]>(INITIAL_LINES);
  private readonly checking = signal(false);
  private readonly statusValue = signal<SpeechStatus | null>(null);
  private readonly phaseValue = signal<TestPhase>('idle');
  private readonly levelValue = signal(0);
  private readonly recordingKept = signal(false);
  private readonly playingValue = signal(false);
  private readonly result = signal<string | null>(null);
  private readonly error = signal<string | null>(null);
  private recording: AudioRecording | null = null;
  private timer: ReturnType<typeof setTimeout> | null = null;
  private micLost = false;
  private ended = false;

  readonly devices = this.deviceList.asReadonly();
  readonly selectedDeviceId = computed(() => (this.deviceList().some((device) => device.deviceId === this.storedDeviceId()) ? this.storedDeviceId() : ''));
  readonly labelsKnown = computed(() => this.deviceList().some((device) => device.label !== ''));
  readonly lines = this.lineList.asReadonly();
  readonly diagnosing = this.checking.asReadonly();
  readonly status = this.statusValue.asReadonly();
  readonly speechNotConfigured = computed(() => this.statusValue()?.reason === SpeechReason.NOT_CONFIGURED);
  readonly phase = this.phaseValue.asReadonly();
  readonly level = this.levelValue.asReadonly();
  readonly hasRecording = this.recordingKept.asReadonly();
  readonly playing = this.playingValue.asReadonly();
  readonly resultText = this.result.asReadonly();
  readonly errorKey = this.error.asReadonly();

  constructor() {
    this.destroyRef.onDestroy(() => this.end());
  }

  start(): void {
    void this.refreshDevices();
    void this.refreshStatus();
  }

  async refreshDevices(): Promise<void> {
    const devices = await this.access.listInputs();
    if (!this.ended) this.deviceList.set(devices);
  }

  selectDevice(value: string): void {
    const id = toAudioDeviceId(value);
    this.storedDeviceId.set(id ?? '');
    if (id === null) {
      this.storage.remove(StorageKeys.AUDIO_INPUT_DEVICE);
    } else {
      this.storage.write(StorageKeys.AUDIO_INPUT_DEVICE, id);
    }
  }

  async runCheck(): Promise<void> {
    if (this.checking() || this.phaseValue() !== 'idle') return;
    this.checking.set(true);
    this.lineList.set(INITIAL_LINES);
    const secure = this.access.isSecureContext();
    this.setLine('secure-context', secure ? 'ok' : 'failed', secure ? MicrophoneCheckKeys.SECURE_OK : MicrophoneCheckKeys.SECURE_FAILED);
    const media = this.access.hasMediaDevices();
    this.setLine('media-devices', media ? 'ok' : 'failed', media ? MicrophoneCheckKeys.MEDIA_OK : MicrophoneCheckKeys.MEDIA_FAILED);
    await this.checkMicrophone(secure && media);
    await this.checkSpeech();
    if (!this.ended) this.checking.set(false);
  }

  async toggleRecording(): Promise<void> {
    if (this.phaseValue() === 'recording') {
      this.finishRecording();
    } else if (this.phaseValue() === 'idle' && !this.checking()) {
      await this.beginRecording();
    }
  }

  async togglePlayback(): Promise<void> {
    if (this.playingValue()) {
      this.playback.stop();
      this.playingValue.set(false);
      return;
    }
    if (this.recording === null || this.phaseValue() !== 'idle') return;
    this.playingValue.set(true);
    const started = await this.playback.play(this.recording, () => this.playingValue.set(false));
    if (started || this.ended) return;
    this.playingValue.set(false);
    this.error.set(MicrophoneRecordKeys.PLAYBACK_FAILED);
  }

  private async refreshStatus(): Promise<StatusAnswer> {
    try {
      const status = await firstValueFrom(this.api.status());
      if (!this.ended) this.statusValue.set(status);
      return { status };
    } catch (error) {
      return { failure: statusOf(error) };
    }
  }

  private async checkMicrophone(possible: boolean): Promise<void> {
    if (!possible) {
      this.setLine('microphone', 'skipped');
      return;
    }
    this.setLine('microphone', 'running');
    const result = await this.withDevice((deviceId) => this.access.probe(deviceId));
    if (this.ended) return;
    if (result === 'ok') {
      this.setLine('microphone', 'ok', MicrophoneCheckKeys.MICROPHONE_OK);
      await this.refreshDevices();
    } else {
      this.setLine('microphone', 'failed', MICROPHONE_CHECK_FAILURE_KEYS[result]);
    }
  }

  private async checkSpeech(): Promise<void> {
    this.setLine('speech', 'running');
    const answer = await this.refreshStatus();
    if (this.ended) return;
    if ('failure' in answer) {
      if (answer.failure === HttpStatus.UNAUTHORIZED) {
        this.setLine('speech', 'skipped');
      } else {
        this.setLine('speech', 'failed', errorKeyFor(answer.failure, {}));
      }
      return;
    }
    const notConfigured = answer.status.reason === SpeechReason.NOT_CONFIGURED;
    const key = notConfigured ? MicrophoneCheckKeys.SPEECH_NOT_CONFIGURED : speechStatusTextKey(answer.status);
    this.setLine('speech', answer.status.ready ? 'ok' : 'failed', key ?? undefined);
  }

  private setLine(id: DiagnosticId, state: DiagnosticState, textKey?: string): void {
    const key = textKey ?? STATE_TEXT_KEYS[state] ?? MicrophoneCheckKeys.PENDING;
    this.lineList.update((lines) => lines.map((line) => (line.id === id ? { id, state, textKey: key } : line)));
  }

  private async beginRecording(): Promise<void> {
    this.playback.stop();
    this.playingValue.set(false);
    this.recording = null;
    this.recordingKept.set(false);
    this.result.set(null);
    this.error.set(null);
    this.levelValue.set(0);
    this.micLost = false;
    this.phaseValue.set('starting');
    const started = await this.withDevice((deviceId) =>
      this.capture.start(
        deviceId,
        (bars) => this.levelValue.set(bars),
        () => this.onMicrophoneLost(),
      ),
    );
    if (this.ended) {
      this.capture.release();
      return;
    }
    if (started === 'cancelled') {
      this.phaseValue.set('idle');
      return;
    }
    if (started !== 'started') {
      this.phaseValue.set('idle');
      this.error.set(MICROPHONE_RECORD_FAILURE_KEYS[started]);
      return;
    }
    if (this.micLost) {
      this.failLost();
      return;
    }
    this.phaseValue.set('recording');
    this.timer = setTimeout(() => this.finishRecording(), SpeechLimits.RECORDING_MAX_MS);
    void this.refreshDevices();
  }

  private onMicrophoneLost(): void {
    this.micLost = true;
    if (this.phaseValue() === 'recording') this.failLost();
  }

  private failLost(): void {
    this.clearTimer();
    this.capture.release();
    this.levelValue.set(0);
    this.phaseValue.set('idle');
    this.error.set(MicrophoneRecordKeys.LOST);
  }

  private finishRecording(): void {
    this.clearTimer();
    this.levelValue.set(0);
    const recording = this.capture.stop();
    if (recording === null) {
      this.phaseValue.set('idle');
      this.error.set(MicrophoneRecordKeys.NOTHING_RECORDED);
      return;
    }
    this.recording = recording;
    this.recordingKept.set(true);
    this.send(recording);
  }

  private send(recording: AudioRecording): void {
    const wav = encodeWav(recording.samples, recording.sampleRate);
    if (wav.byteLength > SpeechLimits.MAX_AUDIO_BYTES) {
      this.phaseValue.set('idle');
      this.error.set(SpeechErrorKeys.TOO_LARGE);
      return;
    }
    this.phaseValue.set('sending');
    this.api
      .transcribe(new Blob([wav], { type: WAV_MEDIA_TYPE }), this.language())
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (answer) => {
          this.phaseValue.set('idle');
          this.result.set(answer.text.trim());
        },
        error: (failure: unknown) => {
          this.phaseValue.set('idle');
          this.error.set(speechTranscribeErrorKey(statusOf(failure), failure instanceof HttpErrorResponse ? failure.error : null));
        },
      });
  }

  private async withDevice<TResult extends string>(open: (deviceId: string | null) => Promise<TResult>): Promise<TResult> {
    const device = this.deviceToOpen();
    const first = await open(device);
    if (device === null || first !== 'no-device' || this.ended) return first;
    this.selectDevice('');
    return open(null);
  }

  private deviceToOpen(): string | null {
    const stored = this.storedDeviceId();
    const listed = this.deviceList();
    if (stored === '' || listed.length === 0) return null;
    if (listed.some((device) => device.deviceId === stored)) return stored;
    this.selectDevice('');
    return null;
  }

  private clearTimer(): void {
    if (this.timer !== null) clearTimeout(this.timer);
    this.timer = null;
  }

  private end(): void {
    this.ended = true;
    this.clearTimer();
    this.capture.release();
    this.playback.release();
    this.recording = null;
  }
}
