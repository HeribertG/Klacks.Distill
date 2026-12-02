// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Data flow of the card "Sprachausgabe" of the settings page: the stored settings (the switch for spoken replies, the voice, the
 * engine the save has to repeat) and the state of the voice from the shared AssistantSpeechService, so the bar and the card
 * always agree. Both load when the card opens and again when the recognition card saved (the revision service); then the state
 * of the microphone is read again too. saveVoice changes only the switch or the voice (the engine is repeated, the address and
 * the key stay as stored) and returns whether it worked, or the i18n key of the refusal, or that the session ended (no text
 * then); a save that worked reloads the settings and the voice state. playSample speaks one fixed sentence through the same
 * route and queue; it must be called inside the click handler. Provided by the card, so the data ends with it.
 * @param settings - The stored settings; null before the first answer
 * @param settingsLoading - True while the settings load
 * @param settingsErrorKey - i18n key of the error text of the last load of the settings; null when it worked
 * @param voice - The state of the voice; null while not known
 * @param voiceLoading - True while the state of the voice is asked
 * @param update - The one field to change
 * @param text - The sentence to speak
 */
import { HttpErrorResponse } from '@angular/common/http';
import { DestroyRef, effect, inject, Injectable, untracked } from '@angular/core';
import { catchError, map, Observable, of, tap } from 'rxjs';
import { HttpStatus } from '../../domain/constants/http-status.constants';
import { speechSaveErrorKey } from '../../domain/helpers/speech-save-error-key.helper';
import { SpeechSettings } from '../../domain/models/speech/speech-settings.interface';
import { VoiceSettingsUpdate } from '../../domain/models/speech/voice-settings-update.interface';
import { DataSpeechService } from '../../infrastructure/api/data-speech.service';
import { AssistantMicrophoneService } from '../assistant/assistant-microphone.service';
import { AssistantSpeechService } from '../assistant/assistant-speech.service';
import { GENERIC_ERROR_KEY } from '../../domain/helpers/error-key.helper';
import { statusOf } from '../shared/http-status.helper';
import { LoadedResource } from '../shared/loaded-resource';
import { WriteResult } from '../shared/write-result.interface';
import { SpeechSettingsRevisionService } from './speech-settings-revision.service';

@Injectable()
export class SpeechVoicePageService {
  private readonly api = inject(DataSpeechService);
  private readonly speech = inject(AssistantSpeechService);
  private readonly microphone = inject(AssistantMicrophoneService);
  private readonly revision = inject(SpeechSettingsRevisionService);
  private readonly destroyRef = inject(DestroyRef);

  private readonly settingsResource = new LoadedResource<SpeechSettings | null>(() => this.api.settings(), null, this.destroyRef);
  private firstRun = true;

  readonly settings = this.settingsResource.value;
  readonly settingsLoading = this.settingsResource.loading;
  readonly settingsErrorKey = this.settingsResource.errorKey;
  readonly voice = this.speech.status;
  readonly voiceLoading = this.speech.refreshing;
  readonly speaking = this.speech.speaking;
  readonly failureKey = this.speech.failureKey;

  constructor() {
    effect(() => {
      this.revision.revision();
      untracked(() => this.reloadAll());
    });
    this.destroyRef.onDestroy(() => this.speech.stop());
  }

  reload(): void {
    this.settingsResource.load();
    this.speech.refresh();
  }

  saveVoice(update: VoiceSettingsUpdate): Observable<WriteResult> {
    const stored = this.settings();
    if (stored === null) return of<WriteResult>({ errorKey: GENERIC_ERROR_KEY, sessionEnded: false });
    return this.api.updateSettings({ engine: stored.engine, ...update }).pipe(
      tap(() => this.reload()),
      map((): WriteResult => ({ errorKey: null, sessionEnded: false })),
      catchError((error: unknown) => {
        const status = statusOf(error);
        return of<WriteResult>({
          errorKey: speechSaveErrorKey(status, error instanceof HttpErrorResponse ? error.error : null),
          sessionEnded: status === HttpStatus.UNAUTHORIZED,
        });
      }),
    );
  }

  playSample(text: string): void {
    this.speech.sample(text);
  }

  stopSample(): void {
    this.speech.stop();
  }

  private reloadAll(): void {
    this.reload();
    if (!this.firstRun) this.microphone.refresh();
    this.firstRun = false;
  }
}
